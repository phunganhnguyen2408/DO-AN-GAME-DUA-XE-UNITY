
using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace ApexCircuitVR
{
    public class CheckpointManager : MonoBehaviour
    {
        [Serializable]
        public class RacerStanding
        {
            public string racerName;
            public int rank;
            public int lap;
            public float finishTime;
            public int score;
            public float progressScore;
            public bool isPlayer;
        }

        [Header("Race Settings")]
        public int totalLaps = 3;
        public CarController playerCar;
        public Transform startFinishLine;
        public List<Transform> checkpoints = new List<Transform>();
        public List<AIBotController> aiBots = new List<AIBotController>();

        [Header("Standings & Score")]
        public List<RacerStanding> standings = new List<RacerStanding>();

        [Header("Race Result")]
        [Tooltip("Tự động ghi kết quả vào RaceModeAndGarageManager khi kết thúc cuộc đua.")]
        public bool saveResultToGarageManager = true;

        [Tooltip("Chỉ tính BOT thắng nếu người chơi đứng hạng 1 mới được tính là thắng.")]
        public bool requireFirstPlaceToWin = true;

        public event Action<int, float> OnLapCompleted;
        public event Action<float, float> OnRaceFinished;
        public event Action<bool> OnWrongWay;

        private int currentLap = 1;
        private int currentCheckpointIndex = -1;

        private float raceTimer;
        private float currentLapStartTime;
        private float bestLapTime = -1f;

        private bool raceStarted;
        private bool raceFinished;
        private bool resultAlreadyRegistered;

        private Vector3 initialSpawnPos;
        private Quaternion initialSpawnRot;
        private bool hasSavedInitialSpawn;

        private bool wasWrongWay;

        private int lastEarnedScore;
        private int totalSavedScore;

        private RaceModeAndGarageManager garageManager;

        public int CurrentLap => currentLap;
        public int TotalLaps => totalLaps;
        public float RaceTimer => raceTimer;
        public float CurrentLapTime => raceStarted ? raceTimer - currentLapStartTime : 0f;
        public float BestLapTime => bestLapTime;

        public bool RaceFinished => raceFinished;
        public bool IsRaceFinished => raceFinished;
        public bool RaceStarted => raceStarted;

        public int CurrentCheckpointIndex => currentCheckpointIndex;
        public int PlayerRank => GetPlayerRank();

        public int LastEarnedScore => lastEarnedScore;
        public int TotalSavedScore => totalSavedScore;

        private void Start()
        {
            totalLaps = Mathf.Max(1, totalLaps);

            totalSavedScore = PlayerPrefs.GetInt(
                "ApexCircuit_TotalScore",
                0
            );

            garageManager = FindFirstObjectByType<RaceModeAndGarageManager>();

            SaveInitialPlayerSpawn();

            SetupFinishLine();
            SetupCheckpoints();

            UpdateStandings();
        }

        private void SaveInitialPlayerSpawn()
        {
            if (playerCar == null || hasSavedInitialSpawn)
                return;

            initialSpawnPos = playerCar.transform.position;
            initialSpawnRot = playerCar.transform.rotation;

            hasSavedInitialSpawn = true;
        }

        private void SetupFinishLine()
        {
            if (startFinishLine == null)
                return;

            GateTriggerRelay relay =
                startFinishLine.GetComponent<GateTriggerRelay>();

            if (relay == null)
                relay = startFinishLine.gameObject.AddComponent<GateTriggerRelay>();

            relay.Init(this, -1, true);
        }

        private void SetupCheckpoints()
        {
            if (checkpoints == null)
                return;

            for (int i = 0; i < checkpoints.Count; i++)
            {
                Transform checkpoint = checkpoints[i];

                if (checkpoint == null)
                    continue;

                GateTriggerRelay relay =
                    checkpoint.GetComponent<GateTriggerRelay>();

                if (relay == null)
                    relay = checkpoint.gameObject.AddComponent<GateTriggerRelay>();

                relay.Init(this, i, false);
            }
        }

        private void Update()
        {
            if (raceStarted && !raceFinished)
                raceTimer += Time.deltaTime;

            UpdateStandings();
            CheckWrongWay();
        }

        private void CheckWrongWay()
        {
            if (
                playerCar == null ||
                checkpoints == null ||
                checkpoints.Count == 0 ||
                !raceStarted ||
                raceFinished
            )
            {
                SetWrongWay(false);
                return;
            }

            int nextIndex = Mathf.Clamp(
                currentCheckpointIndex + 1,
                0,
                checkpoints.Count - 1
            );

            Transform target =
                currentCheckpointIndex >= checkpoints.Count - 1
                    ? startFinishLine
                    : checkpoints[nextIndex];

            if (target == null)
                return;

            Vector3 direction =
                (target.position - playerCar.transform.position).normalized;

            float dot = Vector3.Dot(
                playerCar.transform.forward,
                direction
            );

            bool isWrong =
                dot < -0.55f &&
                playerCar.CurrentSpeedKmh > 12f;

            SetWrongWay(isWrong);
        }

        private void SetWrongWay(bool value)
        {
            if (wasWrongWay == value)
                return;

            wasWrongWay = value;
            OnWrongWay?.Invoke(value);
        }

        public void OnGateTriggered(
            int index,
            bool isStartFinish,
            Collider other
        )
        {
            if (raceFinished || playerCar == null || other == null)
                return;

            CarController detectedCar =
                other.GetComponentInParent<CarController>();

            if (detectedCar != playerCar)
                return;

            if (!isStartFinish)
            {
                HandleCheckpoint(index);
            }
            else
            {
                HandleFinishLine();
            }
        }

        private void HandleCheckpoint(int index)
        {
            if (index != currentCheckpointIndex + 1)
                return;

            currentCheckpointIndex = index;

            if (!raceStarted)
            {
                raceStarted = true;
                currentLap = 1;
                currentLapStartTime = raceTimer;
            }
        }

        private void HandleFinishLine()
        {
            if (!raceStarted)
            {
                raceStarted = true;
                currentLap = 1;
                currentCheckpointIndex = -1;
                currentLapStartTime = raceTimer;
                return;
            }

            if (checkpoints == null || checkpoints.Count == 0)
                return;

            if (currentCheckpointIndex < checkpoints.Count - 1)
                return;

            CompleteLap();
        }

        private void CompleteLap()
        {
            float lapDuration =
                raceTimer - currentLapStartTime;

            if (
                lapDuration > 2f &&
                (bestLapTime < 0f || lapDuration < bestLapTime)
            )
            {
                bestLapTime = lapDuration;
            }

            OnLapCompleted?.Invoke(currentLap, lapDuration);

            if (currentLap >= totalLaps)
            {
                FinishRace();
            }
            else
            {
                currentLap++;
                currentCheckpointIndex = -1;
                currentLapStartTime = raceTimer;
            }
        }

        private void FinishRace()
        {
            if (raceFinished)
                return;

            raceFinished = true;

            UpdateStandings();
            CalculateAndSaveRaceScore();

            RegisterResultWithGarageManager();

            OnRaceFinished?.Invoke(
                raceTimer,
                bestLapTime
            );
        }

        private void RegisterResultWithGarageManager()
        {
            if (!saveResultToGarageManager || resultAlreadyRegistered)
                return;

            resultAlreadyRegistered = true;

            if (garageManager == null)
            {
                garageManager =
                    FindFirstObjectByType<RaceModeAndGarageManager>();
            }

            if (garageManager == null)
                return;

            bool playerWon;

            if (requireFirstPlaceToWin)
                playerWon = GetPlayerRank() == 1;
            else
                playerWon = GetPlayerRank() <= 2;

            garageManager.RegisterRaceResult(playerWon);
        }

        private void CalculateAndSaveRaceScore()
        {
            int rank = GetPlayerRank();

            int rankBonus =
                rank == 1 ? 1000 :
                rank == 2 ? 600 :
                rank == 3 ? 350 :
                150;

            int speedBonus = Mathf.Max(
                100,
                Mathf.RoundToInt(600f - raceTimer * 2f)
            );

            lastEarnedScore = rankBonus + speedBonus;

            totalSavedScore += lastEarnedScore;

            PlayerPrefs.SetInt(
                "ApexCircuit_TotalScore",
                totalSavedScore
            );

            PlayerPrefs.Save();

            UpdateStandings();
        }

        public void RespawnAtLastCheckpoint(
            Transform carTransform,
            Rigidbody rb
        )
        {
            if (carTransform == null || rb == null)
                return;

            Transform target = startFinishLine;

            if (
                currentCheckpointIndex >= 0 &&
                checkpoints != null &&
                currentCheckpointIndex < checkpoints.Count &&
                checkpoints[currentCheckpointIndex] != null
            )
            {
                target = checkpoints[currentCheckpointIndex];
            }

            if (target == null)
                return;

            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;

            carTransform.SetPositionAndRotation(
                target.position + Vector3.up * 0.45f,
                target.rotation
            );
        }

        public void ResetRaceCompletely()
        {
            currentLap = 1;
            currentCheckpointIndex = -1;

            raceTimer = 0f;
            currentLapStartTime = 0f;
            bestLapTime = -1f;

            raceStarted = false;
            raceFinished = false;
            resultAlreadyRegistered = false;

            lastEarnedScore = 0;

            SetWrongWay(false);

            if (playerCar != null && hasSavedInitialSpawn)
            {
                playerCar.FullResetToStart(
                    initialSpawnPos,
                    initialSpawnRot
                );
            }

            UpdateStandings();
        }

        public void UpdateStandings()
        {
            if (standings == null)
                standings = new List<RacerStanding>();

            standings.Clear();

            float playerScore = GetProgressScore(
                currentLap,
                currentCheckpointIndex,
                playerCar != null
                    ? playerCar.transform.position
                    : Vector3.zero
            );

            standings.Add(new RacerStanding
            {
                racerName = "Player",
                lap = currentLap,
                finishTime = raceTimer,
                score = lastEarnedScore,
                progressScore = playerScore,
                isPlayer = true
            });

            if (aiBots != null)
            {
                foreach (AIBotController bot in aiBots)
                {
                    if (bot == null || !bot.gameObject.activeInHierarchy)
                        continue;

                    int botLap = ReadIntMember(
                        bot,
                        "CurrentLap",
                        1
                    );

                    int botWaypoint = ReadIntMember(
                        bot,
                        "CurrentWaypointIndex",
                        0
                    );

                    float botScore = GetProgressScore(
                        botLap,
                        botWaypoint,
                        bot.transform.position
                    );

                    standings.Add(new RacerStanding
                    {
                        racerName = bot.gameObject.name,
                        lap = botLap,
                        finishTime = raceTimer + (playerScore - botScore) * 0.01f,
                        score = 500,
                        progressScore = botScore,
                        isPlayer = false
                    });
                }
            }

            standings.Sort(
                (a, b) => b.progressScore.CompareTo(a.progressScore)
            );

            for (int i = 0; i < standings.Count; i++)
            {
                standings[i].rank = i + 1;

                if (!standings[i].isPlayer)
                {
                    standings[i].score =
                        standings[i].rank == 1 ? 1000 :
                        standings[i].rank == 2 ? 600 :
                        350;
                }
            }
        }

        public int GetPlayerRank()
        {
            if (standings == null)
                return 1;

            for (int i = 0; i < standings.Count; i++)
            {
                if (standings[i].isPlayer)
                    return standings[i].rank;
            }

            return 1;
        }

        private int ReadIntMember(
            Component target,
            string memberName,
            int fallback
        )
        {
            if (target == null)
                return fallback;

            Type type = target.GetType();

            PropertyInfo property = type.GetProperty(
                memberName,
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.Instance
            );

            if (
                property != null &&
                property.PropertyType == typeof(int) &&
                property.GetIndexParameters().Length == 0
            )
            {
                try
                {
                    return (int)property.GetValue(target);
                }
                catch
                {
                    return fallback;
                }
            }

            FieldInfo field = type.GetField(
                memberName,
                BindingFlags.Public |
                BindingFlags.NonPublic |
                BindingFlags.Instance
            );

            if (
                field != null &&
                field.FieldType == typeof(int)
            )
            {
                try
                {
                    return (int)field.GetValue(target);
                }
                catch
                {
                    return fallback;
                }
            }

            return fallback;
        }

        private float GetProgressScore(
            int lap,
            int waypointIndex,
            Vector3 position
        )
        {
            float distanceBonus = 0f;

            if (checkpoints != null && checkpoints.Count > 0)
            {
                int nextIndex = Mathf.Clamp(
                    waypointIndex + 1,
                    0,
                    checkpoints.Count - 1
                );

                Transform nextCheckpoint = checkpoints[nextIndex];

                if (nextCheckpoint != null)
                {
                    distanceBonus = 1f / (
                        1f + Vector3.Distance(
                            position,
                            nextCheckpoint.position
                        )
                    );
                }
            }

            return lap * 10000f +
                   waypointIndex * 100f +
                   distanceBonus;
        }

        public class GateTriggerRelay : MonoBehaviour
        {
            private CheckpointManager manager;

            private int gateIndex;
            private bool isFinish;

            public void Init(
                CheckpointManager mgr,
                int idx,
                bool finish
            )
            {
                manager = mgr;
                gateIndex = idx;
                isFinish = finish;
            }

            private void OnTriggerEnter(Collider other)
            {
                if (manager == null || other == null)
                    return;

                manager.OnGateTriggered(
                    gateIndex,
                    isFinish,
                    other
                );
            }
        }
    }
}
