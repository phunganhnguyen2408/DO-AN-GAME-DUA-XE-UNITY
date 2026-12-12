using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.EventSystems;

namespace ApexCircuitVR
{
    public class RaceModeAndGarageManager : MonoBehaviour
    {
        public enum GameState { MainMenu, Racing }
        public enum RaceMode { SoloFreeRoam, Race1v3 }
        public enum TimeOfDay { Day, Night }

        [Serializable]
        public class RaceCarEntry
        {
            public string label;
            public GameObject carObject;
            public Color paintColor = Color.red;
            public bool isPlayer;
        }

        [Serializable]
        public class RaceRecord
        {
            public string mode;
            public string result;
            public string date;
            public float duration;
        }

        [Serializable]
        public class ModeStatistics
        {
            public int totalPlays;
            public int wins;
            public int losses;
            public float lastDuration;
            public float bestTime;
            public float longestSession;
            public List<RaceRecord> history = new List<RaceRecord>();
        }

        [Serializable]
        private class StatisticsSaveData
        {
            public ModeStatistics solo = new ModeStatistics();
            public ModeStatistics race = new ModeStatistics();
        }

        [Header("Cars & Visuals")]
        public List<RaceCarEntry> cars = new List<RaceCarEntry>();
        public Renderer playerChassisRenderer;
        public CarController playerCarController;

        [Header("Engine Audio")]
        public AudioSource engineAudioSource;

        [Range(1f, 3f)]
        public float engineVolumeMultiplier = 1.8f;

        [Header("Lighting")]
        public Light[] playerHeadlights;

        [Header("Settings")]
        public bool lockCursorWhileRacing = true;

        [Header("Menu Appearance (độ đục: càng nhỏ càng trong suốt)")]
        [Range(0.05f, 0.9f)]
        public float menuPanelAlpha = 0.55f;

        [Range(0.05f, 0.9f)]
        public float menuButtonAlpha = 0.70f;

        [Range(0.05f, 0.9f)]
        public float pausePanelAlpha = 0.60f;

        [Range(0.05f, 0.9f)]
        public float statisticsPanelAlpha = 0.72f;

        [Header("Statistics")]
        [Range(5, 100)]
        public int maximumHistoryEntries = 30;

        private const string StatisticsKey = "APEX_CIRCUIT_RACE_STATISTICS";

        private float originalEngineVolume;
        private float raceElapsedTime;

        private GameState state = GameState.MainMenu;
        private RaceMode selectedMode = RaceMode.Race1v3;
        private TimeOfDay selectedTime = TimeOfDay.Day;

        private int selectedCarIndex;
        private int selectedBodyStyleIndex;

        private bool isPaused;
        private bool initialTransformsSaved;
        private bool sessionRunning;
        private bool sessionResultSaved;

        private readonly string[] bodyStyleNames =
        {
            "GT-R SUPER",
            "F1 FORMULA",
            "MUSCLE V8",
            "LE MANS HYPER"
        };

        private readonly Color[] bodyColors =
        {
            new Color(0.90f, 0.10f, 0.12f),
            new Color(0.10f, 0.42f, 0.95f),
            new Color(0.96f, 0.80f, 0.10f),
            new Color(0.12f, 0.82f, 0.36f)
        };

        private readonly string[] colorNames =
        {
            "ĐỎ RACING",
            "XANH COBALT",
            "VÀNG GOLD",
            "XANH LÁ VIPER"
        };

        private readonly List<Material> generatedMaterials =
            new List<Material>();

        private StatisticsSaveData statistics = new StatisticsSaveData();

        private GameObject menuCanvasObj;
        private GameObject pauseCanvasObj;
        private GameObject pausePanelObj;
        private GameObject statisticsPanelObj;

        private Text modeText;
        private Text timeText;
        private Text carModelText;
        private Text colorText;

        private Text statisticsContentText;
        private Text statisticsTitleText;

        private Vector3[] initialBotPositions;
        private Quaternion[] initialBotRotations;

        private Vector3 initialPlayerPosition;
        private Quaternion initialPlayerRotation;

        public bool IsInMenu => state == GameState.MainMenu;

        private void Start()
        {
            LoadStatistics();

            FindPlayerController();
            SaveInitialBotTransforms();
            SaveInitialPlayerTransform();

            SetupEventSystem();
            SetupEngineAudio();
            SetupHeadlights();

            ApplyBodyStyleAndColor();

            BuildMenuUI();
            BuildPauseUI();
            BuildStatisticsUI();

            ApplyLightingPreset();
            EnterMainMenu(false);
        }

        private void Update()
        {
            if (Keyboard.current == null)
                return;

            if (Keyboard.current.escapeKey.wasPressedThisFrame &&
                state == GameState.Racing)
            {
                if (isPaused)
                    ResumeRace();
                else
                    PauseRace();
            }

            if (state == GameState.Racing && !isPaused && sessionRunning)
            {
                raceElapsedTime += Time.deltaTime;
            }
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            foreach (Material mat in generatedMaterials)
            {
                if (mat != null)
                    Destroy(mat);
            }

            generatedMaterials.Clear();
        }

        // =========================================================
        // INITIAL SETUP
        // =========================================================

        private void FindPlayerController()
        {
            if (playerCarController != null)
                return;

            foreach (RaceCarEntry car in cars)
            {
                if (car == null || !car.isPlayer || car.carObject == null)
                    continue;

                playerCarController =
                    car.carObject.GetComponent<CarController>();

                if (playerCarController != null)
                    return;
            }

            foreach (RaceCarEntry car in cars)
            {
                if (car == null || car.carObject == null)
                    continue;

                playerCarController =
                    car.carObject.GetComponent<CarController>();

                if (playerCarController != null)
                    return;
            }
        }

        private void SetupEventSystem()
        {
            EventSystem eventSystem =
                FindFirstObjectByType<EventSystem>();

            if (eventSystem == null)
            {
                GameObject eventObject =
                    new GameObject("Apex_EventSystem");

                eventSystem =
                    eventObject.AddComponent<EventSystem>();
            }

            StandaloneInputModule oldModule =
                eventSystem.GetComponent<StandaloneInputModule>();

            if (oldModule != null)
                Destroy(oldModule);

            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
                eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        private void SetupEngineAudio()
        {
            if (engineAudioSource == null && playerCarController != null)
            {
                AudioSource[] sources =
                    playerCarController.GetComponentsInChildren<AudioSource>(true);

                foreach (AudioSource source in sources)
                {
                    if (source != null && source.clip != null)
                    {
                        engineAudioSource = source;
                        break;
                    }
                }
            }

            if (engineAudioSource != null)
            {
                originalEngineVolume = engineAudioSource.volume;
                ApplyEngineVolume();
            }
        }

        private void ApplyEngineVolume()
        {
            if (engineAudioSource == null)
                return;

            engineAudioSource.volume = Mathf.Clamp01(
                originalEngineVolume * engineVolumeMultiplier
            );
        }

        private void SetupHeadlights()
        {
            if (playerHeadlights != null && playerHeadlights.Length > 0)
                return;

            if (playerCarController == null)
                return;

            List<Light> foundLights = new List<Light>();

            Light[] allLights =
                playerCarController.GetComponentsInChildren<Light>(true);

            foreach (Light lightSource in allLights)
            {
                if (lightSource == null)
                    continue;

                string lightName =
                    lightSource.gameObject.name.ToLowerInvariant();

                if (lightName.Contains("headlight") ||
                    lightName.Contains("head_light") ||
                    lightName.Contains("frontlight") ||
                    lightName.Contains("front_light") ||
                    lightName.Contains("head lamp"))
                {
                    foundLights.Add(lightSource);
                }
            }

            playerHeadlights = foundLights.ToArray();
        }

        private void SaveInitialPlayerTransform()
        {
            if (playerCarController == null)
                return;

            initialPlayerPosition =
                playerCarController.transform.position;

            initialPlayerRotation =
                playerCarController.transform.rotation;
        }

        private void SaveInitialBotTransforms()
        {
            initialBotPositions = new Vector3[cars.Count];
            initialBotRotations = new Quaternion[cars.Count];

            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i] == null || cars[i].carObject == null)
                    continue;

                initialBotPositions[i] =
                    cars[i].carObject.transform.position;

                initialBotRotations[i] =
                    cars[i].carObject.transform.rotation;
            }

            initialTransformsSaved = true;
        }

        // =========================================================
        // STATISTICS SAVE / LOAD
        // =========================================================

        private void LoadStatistics()
        {
            string json = PlayerPrefs.GetString(StatisticsKey, "");

            if (string.IsNullOrEmpty(json))
            {
                statistics = new StatisticsSaveData();
                return;
            }

            try
            {
                statistics =
                    JsonUtility.FromJson<StatisticsSaveData>(json);

                if (statistics == null)
                    statistics = new StatisticsSaveData();

                if (statistics.solo == null)
                    statistics.solo = new ModeStatistics();

                if (statistics.race == null)
                    statistics.race = new ModeStatistics();

                if (statistics.solo.history == null)
                    statistics.solo.history = new List<RaceRecord>();

                if (statistics.race.history == null)
                    statistics.race.history = new List<RaceRecord>();
            }
            catch
            {
                statistics = new StatisticsSaveData();
            }
        }

        private void SaveStatistics()
        {
            string json = JsonUtility.ToJson(statistics);

            PlayerPrefs.SetString(StatisticsKey, json);
            PlayerPrefs.Save();
        }

        private ModeStatistics GetSelectedStatistics()
        {
            return selectedMode == RaceMode.SoloFreeRoam
                ? statistics.solo
                : statistics.race;
        }

        private void AddHistory(
            ModeStatistics target,
            string modeName,
            string result,
            float duration)
        {
            RaceRecord record = new RaceRecord();

            record.mode = modeName;
            record.result = result;
            record.duration = duration;
            record.date = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");

            target.history.Insert(0, record);

            while (target.history.Count > maximumHistoryEntries)
                target.history.RemoveAt(target.history.Count - 1);
        }

        private string FormatTime(float seconds)
        {
            TimeSpan time = TimeSpan.FromSeconds(Mathf.Max(0f, seconds));

            return string.Format(
                "{0:00}:{1:00}.{2:00}",
                (int)time.TotalMinutes,
                time.Seconds,
                time.Milliseconds / 10
            );
        }

        private string FormatLongTime(float seconds)
        {
            TimeSpan time = TimeSpan.FromSeconds(Mathf.Max(0f, seconds));

            return string.Format(
                "{0:00}:{1:00}:{2:00}",
                (int)time.TotalHours,
                time.Minutes,
                time.Seconds
            );
        }

        private void SaveSoloSession()
        {
            if (!sessionRunning || sessionResultSaved ||
                selectedMode != RaceMode.SoloFreeRoam)
                return;

            ModeStatistics data = statistics.solo;

            data.totalPlays++;
            data.lastDuration = raceElapsedTime;
            data.longestSession =
                Mathf.Max(data.longestSession, raceElapsedTime);

            AddHistory(
                data,
                "SOLO",
                "ĐÃ KẾT THÚC PHIÊN LÁI",
                raceElapsedTime
            );

            sessionResultSaved = true;
            sessionRunning = false;

            SaveStatistics();
        }

        // Gọi hàm này khi người chơi hoàn thành cuộc đua.
        // playerWon = true: người chơi thắng.
        // playerWon = false: người chơi thua.
        public void RegisterRaceResult(bool playerWon)
        {
            if (state != GameState.Racing ||
                selectedMode != RaceMode.Race1v3 ||
                !sessionRunning ||
                sessionResultSaved)
                return;

            ModeStatistics data = statistics.race;

            data.totalPlays++;
            data.lastDuration = raceElapsedTime;

            if (playerWon)
            {
                data.wins++;

                if (data.bestTime <= 0f ||
                    raceElapsedTime < data.bestTime)
                {
                    data.bestTime = raceElapsedTime;
                }
            }
            else
            {
                data.losses++;
            }

            AddHistory(
                data,
                "ĐUA 1 VS 3 BOT",
                playerWon ? "CHIẾN THẮNG" : "THẤT BẠI",
                raceElapsedTime
            );

            sessionResultSaved = true;
            sessionRunning = false;

            SaveStatistics();

        }

        // Hàm thay thế nếu CheckpointManager muốn dùng tên này.
        public void CompleteRace(bool playerWon)
        {
            RegisterRaceResult(playerWon);
        }

        public void ClearStatistics()
        {
            statistics = new StatisticsSaveData();
            SaveStatistics();
            RefreshStatisticsUI();
        }

        // =========================================================
        // PAUSE MENU
        // =========================================================

        private void BuildPauseUI()
        {
            pauseCanvasObj = new GameObject("Apex_Pause_UI");

            Canvas canvas = pauseCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler =
                pauseCanvasObj.AddComponent<CanvasScaler>();

            scaler.uiScaleMode =
                CanvasScaler.ScaleMode.ScaleWithScreenSize;

            scaler.referenceResolution = new Vector2(1280, 720);

            pauseCanvasObj.AddComponent<GraphicRaycaster>();

            pausePanelObj = new GameObject("PausePanel");
            pausePanelObj.transform.SetParent(pauseCanvasObj.transform, false);

            Image background = pausePanelObj.AddComponent<Image>();
            background.color =
                new Color(0.01f, 0.02f, 0.035f, pausePanelAlpha);

            RectTransform panelRect =
                pausePanelObj.GetComponent<RectTransform>();

            panelRect.anchorMin = new Vector2(0.32f, 0.18f);
            panelRect.anchorMax = new Vector2(0.68f, 0.82f);
            panelRect.offsetMin = Vector2.zero;
            panelRect.offsetMax = Vector2.zero;

            AddOutline(
                pausePanelObj,
                new Color(0.05f, 0.75f, 1f, 0.95f),
                2f
            );

            CreateLabel(
                pausePanelObj.transform,
                "RACE PAUSED",
                32,
                new Vector2(0.5f, 0.85f),
                Color.white
            );

            CreateLabel(
                pausePanelObj.transform,
                "APEX CIRCUIT VR",
                16,
                new Vector2(0.5f, 0.75f),
                new Color(0.1f, 0.8f, 1f)
            );

            CreateButton(
                pausePanelObj.transform,
                "TIẾP TỤC ĐUA",
                new Vector2(0.5f, 0.59f),
                new Color(0.02f, 0.42f, 0.28f, 0.95f),
                ResumeRace,
                new Vector2(340, 55)
            );

            CreateButton(
                pausePanelObj.transform,
                "CHƠI LẠI",
                new Vector2(0.5f, 0.40f),
                new Color(0.05f, 0.28f, 0.62f, 0.95f),
                RestartRace,
                new Vector2(340, 55)
            );

            CreateButton(
                pausePanelObj.transform,
                "VỀ MENU CHÍNH",
                new Vector2(0.5f, 0.21f),
                new Color(0.55f, 0.10f, 0.15f, 0.95f),
                ReturnToMenu,
                new Vector2(340, 55)
            );

            pausePanelObj.SetActive(false);
        }

        public void PauseRace()
        {
            if (state != GameState.Racing || isPaused)
                return;

            isPaused = true;
            Time.timeScale = 0f;

            if (pausePanelObj != null)
                pausePanelObj.SetActive(true);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void ResumeRace()
        {
            if (!isPaused)
                return;

            isPaused = false;
            Time.timeScale = 1f;

            if (pausePanelObj != null)
                pausePanelObj.SetActive(false);

            SetRacingCursor();
        }

        public void RestartRace()
        {
            if (selectedMode == RaceMode.SoloFreeRoam)
                SaveSoloSession();

            isPaused = false;
            Time.timeScale = 1f;

            if (pausePanelObj != null)
                pausePanelObj.SetActive(false);

            StartRace();
        }

        public void ReturnToMenu()
        {
            if (selectedMode == RaceMode.SoloFreeRoam)
                SaveSoloSession();

            EnterMainMenu(true);
        }

        // =========================================================
        // MAIN MENU
        // =========================================================

        public void EnterMainMenu(bool resetRace = true)
        {
            state = GameState.MainMenu;
            isPaused = false;

            Time.timeScale = 1f;

            if (pausePanelObj != null)
                pausePanelObj.SetActive(false);

            if (statisticsPanelObj != null)
                statisticsPanelObj.SetActive(false);

            if (resetRace)
                ResetAllRaceProgress();

            if (menuCanvasObj != null)
                menuCanvasObj.SetActive(true);

            if (playerCarController != null)
                playerCarController.enabled = false;

            SetBotsActive(false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        // =========================================================
        // RESET
        // =========================================================

        private void ResetAllRaceProgress()
        {
            CheckpointManager cpMgr =
                FindFirstObjectByType<CheckpointManager>();

            if (cpMgr != null)
                cpMgr.ResetRaceCompletely();

            if (playerCarController != null)
            {
                Rigidbody playerRb =
                    playerCarController.GetComponent<Rigidbody>();

                if (playerRb != null)
                {
                    playerRb.linearVelocity = Vector3.zero;
                    playerRb.angularVelocity = Vector3.zero;

                    playerRb.position = initialPlayerPosition;
                    playerRb.rotation = initialPlayerRotation;

                    playerRb.Sleep();
                }

                playerCarController.transform.SetPositionAndRotation(
                    initialPlayerPosition,
                    initialPlayerRotation
                );
            }

            if (!initialTransformsSaved)
                return;

            for (int i = 0; i < cars.Count; i++)
            {
                if (cars[i] == null ||
                    cars[i].isPlayer ||
                    cars[i].carObject == null)
                    continue;

                if (i >= initialBotPositions.Length)
                    continue;

                GameObject bot = cars[i].carObject;

                Rigidbody botRb = bot.GetComponent<Rigidbody>();

                if (botRb != null)
                {
                    botRb.linearVelocity = Vector3.zero;
                    botRb.angularVelocity = Vector3.zero;

                    botRb.position = initialBotPositions[i];
                    botRb.rotation = initialBotRotations[i];

                    botRb.Sleep();
                }

                bot.transform.SetPositionAndRotation(
                    initialBotPositions[i],
                    initialBotRotations[i]
                );
            }
        }

        // =========================================================
        // START RACE
        // =========================================================

        public void StartRace()
        {
            state = GameState.Racing;
            isPaused = false;

            Time.timeScale = 1f;

            if (pausePanelObj != null)
                pausePanelObj.SetActive(false);

            if (statisticsPanelObj != null)
                statisticsPanelObj.SetActive(false);

            ResetAllRaceProgress();

            if (menuCanvasObj != null)
                menuCanvasObj.SetActive(false);

            if (playerCarController != null)
                playerCarController.enabled = true;

            SetBotsActive(selectedMode == RaceMode.Race1v3);

            ApplyLightingPreset();
            ApplyEngineVolume();

            raceElapsedTime = 0f;
            sessionRunning = true;
            sessionResultSaved = false;

            SetRacingCursor();
        }

        private void SetRacingCursor()
        {
            if (lockCursorWhileRacing)
            {
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
            }
        }

        private void SetBotsActive(bool active)
        {
            foreach (RaceCarEntry car in cars)
            {
                if (car != null && !car.isPlayer && car.carObject != null)
                    car.carObject.SetActive(active);
            }
        }

        // =========================================================
        // GAME MODE
        // =========================================================

        private void CycleMode()
        {
            selectedMode =
                selectedMode == RaceMode.Race1v3
                ? RaceMode.SoloFreeRoam
                : RaceMode.Race1v3;

            if (modeText != null)
            {
                modeText.text =
                    selectedMode == RaceMode.Race1v3
                    ? "01  |  ĐUA 1 VS 3 BOT"
                    : "01  |  LÁI TỰ DO SOLO";
            }
        }

        // =========================================================
        // DAY / NIGHT
        // =========================================================

        private void CycleTimeOfDay()
        {
            selectedTime =
                selectedTime == TimeOfDay.Day
                ? TimeOfDay.Night
                : TimeOfDay.Day;

            ApplyLightingPreset();

            if (timeText != null)
            {
                timeText.text =
                    selectedTime == TimeOfDay.Day
                    ? "02  |  BAN NGÀY"
                    : "02  |  BAN ĐÊM";
            }
        }

        private void ApplyLightingPreset()
        {
            bool isDay = selectedTime == TimeOfDay.Day;

            Light sun = RenderSettings.sun;

            if (sun == null)
            {
                Light[] lights =
                    FindObjectsByType<Light>(FindObjectsSortMode.None);

                foreach (Light lightSource in lights)
                {
                    if (lightSource.type == LightType.Directional)
                    {
                        sun = lightSource;
                        break;
                    }
                }
            }

            if (sun != null)
            {
                sun.intensity = isDay ? 2.45f : 0.025f;

                sun.color = isDay
                    ? new Color(1f, 0.97f, 0.90f)
                    : new Color(0.12f, 0.14f, 0.25f);
            }

            RenderSettings.ambientMode =
                UnityEngine.Rendering.AmbientMode.Flat;

            RenderSettings.ambientIntensity = isDay ? 1.35f : 0.04f;

            RenderSettings.ambientLight = isDay
                ? new Color(0.55f, 0.60f, 0.68f)
                : new Color(0.008f, 0.012f, 0.025f);

            RenderSettings.ambientSkyColor = isDay
                ? new Color(0.78f, 0.89f, 1f)
                : new Color(0.012f, 0.016f, 0.035f);

            RenderSettings.ambientEquatorColor = isDay
                ? new Color(0.86f, 0.90f, 0.88f)
                : new Color(0.015f, 0.02f, 0.035f);

            RenderSettings.ambientGroundColor = isDay
                ? new Color(0.45f, 0.52f, 0.36f)
                : new Color(0.008f, 0.01f, 0.018f);

            RenderSettings.fog = true;

            RenderSettings.fogColor = isDay
                ? new Color(0.76f, 0.88f, 0.98f)
                : new Color(0.008f, 0.012f, 0.028f);

            if (RenderSettings.skybox != null &&
                RenderSettings.skybox.HasProperty("_Exposure"))
            {
                RenderSettings.skybox.SetFloat(
                    "_Exposure",
                    isDay ? 1.35f : 0.22f
                );
            }

            if (playerHeadlights != null)
            {
                foreach (Light headlight in playerHeadlights)
                {
                    if (headlight != null)
                        headlight.enabled = !isDay;
                }
            }

            DynamicGI.UpdateEnvironment();
        }

        // =========================================================
        // CAR STYLE
        // =========================================================

        private void CycleBodyStyle()
        {
            selectedBodyStyleIndex =
                (selectedBodyStyleIndex + 1) % bodyStyleNames.Length;

            ApplyBodyStyleAndColor();

            if (carModelText != null)
            {
                carModelText.text =
                    $"03  |  {bodyStyleNames[selectedBodyStyleIndex]}";
            }
        }

        private void CycleCarColor()
        {
            selectedCarIndex =
                (selectedCarIndex + 1) % bodyColors.Length;

            ApplyBodyStyleAndColor();

            if (colorText != null)
            {
                colorText.text =
                    $"04  |  MÀU SƠN: {colorNames[selectedCarIndex]}";
            }
        }

        private Material CreateRuntimeMaterial(
            Material source,
            Color color)
        {
            Shader shader =
                Shader.Find("Universal Render Pipeline/Lit");

            if (shader == null)
                shader = Shader.Find("Standard");

            if (shader == null)
                return null;

            Material mat = source != null
                ? new Material(source)
                : new Material(shader);

            mat.color = color;

            generatedMaterials.Add(mat);

            return mat;
        }

        private void ApplyBodyStyleAndColor()
        {
            if (playerCarController == null)
                return;

            Transform visuals =
                playerCarController.transform.Find("Car_Visuals");

            if (visuals == null)
                return;

            Color selectedColor = bodyColors[selectedCarIndex];

            if (playerChassisRenderer != null)
                playerChassisRenderer.material.color = selectedColor;

            foreach (Renderer renderer in
                visuals.GetComponentsInChildren<Renderer>(true))
            {
                string objectName = renderer.gameObject.name;

                if (objectName.Contains("Chassis") ||
                    objectName.Contains("Front_Nose") ||
                    objectName.Contains("Hood_Slope") ||
                    objectName.Contains("Fender") ||
                    objectName.Contains("Roof_Cap") ||
                    objectName.Contains("Rear_Deck") ||
                    objectName.Contains("StyleKit_"))
                {
                    if (!objectName.Contains("Carbon") &&
                        !objectName.Contains("Intake") &&
                        !objectName.Contains("Wing"))
                    {
                        renderer.material.color = selectedColor;
                    }
                }
            }

            Transform oldKit =
                visuals.Find("Dynamic_BodyStyle_Kit");

            if (oldKit != null)
                Destroy(oldKit.gameObject);

            SetPartActive(visuals, "Cabin_Roof", true);
            SetPartActive(visuals, "Roof_Cap", true);
            SetPartActive(visuals, "Windshield_Front", true);

            SetPartActive(visuals, "Fender_FL", true);
            SetPartActive(visuals, "Fender_FR", true);
            SetPartActive(visuals, "Fender_RL", true);
            SetPartActive(visuals, "Fender_RR", true);

            SetPartActive(visuals, "Spoiler_Wing", true);
            SetPartActive(visuals, "Spoiler_Pylon_L", true);
            SetPartActive(visuals, "Spoiler_Pylon_R", true);

            GameObject kitRoot =
                new GameObject("Dynamic_BodyStyle_Kit");

            kitRoot.transform.SetParent(visuals, false);

            Material sourceMaterial =
                playerChassisRenderer != null
                ? playerChassisRenderer.sharedMaterial
                : null;

            if (sourceMaterial == null)
            {
                foreach (Renderer renderer in
                    visuals.GetComponentsInChildren<Renderer>(true))
                {
                    if (renderer.gameObject.name.Contains("Chassis"))
                    {
                        sourceMaterial = renderer.sharedMaterial;
                        break;
                    }
                }
            }

            Material bodyMat =
                CreateRuntimeMaterial(sourceMaterial, selectedColor);

            Material carbonMat =
                CreateRuntimeMaterial(null, new Color(0.10f, 0.11f, 0.13f));

            if (selectedBodyStyleIndex == 0)
            {
                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_SideCanard_L",
                    new Vector3(-1.02f, 0.34f, 1.85f),
                    new Vector3(0.08f, 0.12f, 0.45f),
                    carbonMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_SideCanard_R",
                    new Vector3(1.02f, 0.34f, 1.85f),
                    new Vector3(0.08f, 0.12f, 0.45f),
                    carbonMat
                );
            }
            else if (selectedBodyStyleIndex == 1)
            {
                SetPartActive(visuals, "Cabin_Roof", false);
                SetPartActive(visuals, "Roof_Cap", false);
                SetPartActive(visuals, "Windshield_Front", false);

                SetPartActive(visuals, "Fender_FL", false);
                SetPartActive(visuals, "Fender_FR", false);
                SetPartActive(visuals, "Fender_RL", false);
                SetPartActive(visuals, "Fender_RR", false);

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_F1_NoseCone",
                    new Vector3(0f, 0.38f, 2.45f),
                    new Vector3(0.55f, 0.22f, 1.25f),
                    bodyMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_F1_FrontWing",
                    new Vector3(0f, 0.22f, 2.75f),
                    new Vector3(2.25f, 0.07f, 0.52f),
                    carbonMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_F1_Airbox",
                    new Vector3(0f, 1.02f, -0.35f),
                    new Vector3(0.45f, 0.48f, 0.75f),
                    bodyMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_F1_Halo",
                    new Vector3(0f, 0.86f, 0.25f),
                    new Vector3(0.75f, 0.08f, 0.75f),
                    carbonMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_F1_RearWingWide",
                    new Vector3(0f, 1.15f, -2.12f),
                    new Vector3(2.15f, 0.12f, 0.48f),
                    carbonMat
                );
            }
            else if (selectedBodyStyleIndex == 2)
            {
                SetPartActive(visuals, "Spoiler_Wing", false);
                SetPartActive(visuals, "Spoiler_Pylon_L", false);
                SetPartActive(visuals, "Spoiler_Pylon_R", false);

                Material chromeMat =
                    CreateRuntimeMaterial(null, new Color(0.85f, 0.88f, 0.92f));

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_Muscle_Blower",
                    new Vector3(0f, 0.84f, 1.15f),
                    new Vector3(0.58f, 0.26f, 0.85f),
                    chromeMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_Muscle_IntakeRed",
                    new Vector3(0f, 0.90f, 1.56f),
                    new Vector3(0.52f, 0.14f, 0.12f),
                    bodyMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_Muscle_Ducktail",
                    new Vector3(0f, 0.82f, -2.05f),
                    new Vector3(1.85f, 0.18f, 0.26f),
                    bodyMat
                );
            }
            else if (selectedBodyStyleIndex == 3)
            {
                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_Hyper_SharkFin",
                    new Vector3(0f, 1.12f, -1.15f),
                    new Vector3(0.08f, 0.45f, 1.65f),
                    bodyMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_Hyper_RoofScoop",
                    new Vector3(0f, 1.24f, -0.22f),
                    new Vector3(0.42f, 0.16f, 0.65f),
                    carbonMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_Hyper_Endplate_L",
                    new Vector3(-0.98f, 0.95f, -1.95f),
                    new Vector3(0.06f, 0.45f, 0.55f),
                    bodyMat
                );

                CreateKitPart(
                    kitRoot.transform,
                    "StyleKit_Hyper_Endplate_R",
                    new Vector3(0.98f, 0.95f, -1.95f),
                    new Vector3(0.06f, 0.45f, 0.55f),
                    bodyMat
                );
            }
        }

        private void SetPartActive(
            Transform root,
            string childName,
            bool active)
        {
            Transform part = root.Find(childName);

            if (part != null)
                part.gameObject.SetActive(active);
        }

        private void CreateKitPart(
            Transform parent,
            string partName,
            Vector3 localPos,
            Vector3 scale,
            Material mat)
        {
            GameObject part =
                GameObject.CreatePrimitive(PrimitiveType.Cube);

            part.name = partName;

            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPos;
            part.transform.localRotation = Quaternion.identity;
            part.transform.localScale = scale;

            Collider partCollider = part.GetComponent<Collider>();

            if (partCollider != null)
                Destroy(partCollider);

            Renderer partRenderer = part.GetComponent<Renderer>();

            if (partRenderer != null && mat != null)
                partRenderer.sharedMaterial = mat;
        }

        // =========================================================
        // GARAGE MENU
        // =========================================================

        private void BuildMenuUI()
        {
            menuCanvasObj = new GameObject("Apex_Mode_UI");

            Canvas canvas = menuCanvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            CanvasScaler scaler =
                menuCanvasObj.AddComponent<CanvasScaler>();

            scaler.uiScaleMode =
                CanvasScaler.ScaleMode.ScaleWithScreenSize;

            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 0.5f;

            menuCanvasObj.AddComponent<GraphicRaycaster>();

            GameObject panel = new GameObject("Garage_Menu_Panel");
            panel.transform.SetParent(menuCanvasObj.transform, false);

            Image bg = panel.AddComponent<Image>();
            bg.color = new Color(0.01f, 0.02f, 0.035f, menuPanelAlpha);

            RectTransform pr = panel.GetComponent<RectTransform>();

            pr.anchorMin = new Vector2(0.64f, 0.045f);
            pr.anchorMax = new Vector2(0.985f, 0.955f);
            pr.offsetMin = Vector2.zero;
            pr.offsetMax = Vector2.zero;

            AddOutline(
                panel,
                new Color(0.02f, 0.75f, 1f, 0.95f),
                2f
            );

            GameObject accent = new GameObject("Top_Accent");
            accent.transform.SetParent(panel.transform, false);

            Image accentImage = accent.AddComponent<Image>();
            accentImage.color = new Color(0.02f, 0.78f, 1f, 0.95f);

            RectTransform accentRect =
                accent.GetComponent<RectTransform>();

            accentRect.anchorMin = new Vector2(0f, 0.99f);
            accentRect.anchorMax = new Vector2(1f, 1f);
            accentRect.offsetMin = Vector2.zero;
            accentRect.offsetMax = Vector2.zero;

            CreateMenuLabel(
                panel.transform,
                "APEX CIRCUIT",
                29,
                new Vector2(0.5f, 0.92f),
                Color.white,
                FontStyle.Bold
            );

            CreateMenuLabel(
                panel.transform,
                "VR RACING GARAGE",
                16,
                new Vector2(0.5f, 0.855f),
                new Color(0.1f, 0.8f, 1f),
                FontStyle.Bold
            );

            CreateMenuLabel(
                panel.transform,
                "BUILD YOUR CAR  |  OWN THE TRACK",
                11,
                new Vector2(0.5f, 0.80f),
                new Color(0.82f, 0.9f, 1f),
                FontStyle.Normal
            );

            CreateMenuDivider(panel.transform, 0.775f);

            modeText = CreateMenuButton(
                panel.transform,
                "01  |  ĐUA 1 VS 3 BOT",
                new Vector2(0.5f, 0.69f),
                new Color(0.03f, 0.11f, 0.17f, 1f),
                CycleMode
            );

            timeText = CreateMenuButton(
                panel.transform,
                "02  |  BAN NGÀY",
                new Vector2(0.5f, 0.57f),
                new Color(0.03f, 0.11f, 0.17f, 1f),
                CycleTimeOfDay
            );

            carModelText = CreateMenuButton(
                panel.transform,
                "03  |  GT-R SUPER",
                new Vector2(0.5f, 0.45f),
                new Color(0.03f, 0.11f, 0.17f, 1f),
                CycleBodyStyle
            );

            colorText = CreateMenuButton(
                panel.transform,
                "04  |  MÀU SƠN: ĐỎ RACING",
                new Vector2(0.5f, 0.33f),
                new Color(0.03f, 0.11f, 0.17f, 1f),
                CycleCarColor
            );

            CreateMenuButton(
                panel.transform,
                "XEM THÀNH TÍCH",
                new Vector2(0.5f, 0.205f),
                new Color(0.05f, 0.16f, 0.24f, 1f),
                ShowStatistics,
                false,
                new Vector2(0f, 0.08f)
            );

            CreateMenuButton(
                panel.transform,
                "START RACE   >",
                new Vector2(0.5f, 0.095f),
                new Color(0.02f, 0.50f, 0.27f, 1f),
                StartRace,
                true,
                new Vector2(0f, 0.10f)
            );
        }

        private void CreateMenuDivider(Transform parent, float y)
        {
            GameObject line = new GameObject("Menu_Divider");
            line.transform.SetParent(parent, false);

            Image img = line.AddComponent<Image>();
            img.color = new Color(0.12f, 0.65f, 0.85f, 0.75f);

            RectTransform rt = line.GetComponent<RectTransform>();

            rt.anchorMin = new Vector2(0.08f, y);
            rt.anchorMax = new Vector2(0.92f, y + 0.003f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        // =========================================================
        // STATISTICS SCREEN
        // =========================================================

        private void BuildStatisticsUI()
        {
            statisticsPanelObj = new GameObject("Apex_Statistics_Panel");
            statisticsPanelObj.transform.SetParent(
                menuCanvasObj.transform, false);

            Image background = statisticsPanelObj.AddComponent<Image>();
            background.color = new Color(0.01f, 0.02f, 0.035f, statisticsPanelAlpha);

            RectTransform rect =
                statisticsPanelObj.GetComponent<RectTransform>();

            rect.anchorMin = new Vector2(0.12f, 0.10f);
            rect.anchorMax = new Vector2(0.88f, 0.90f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            AddOutline(
                statisticsPanelObj,
                new Color(0.05f, 0.75f, 1f, 1f),
                2f
            );

            statisticsTitleText = CreateLabel(
                statisticsPanelObj.transform,
                "THÀNH TÍCH ĐUA XE",
                26,
                new Vector2(0.5f, 0.92f),
                Color.white
            );

            statisticsContentText = CreateLabel(
                statisticsPanelObj.transform,
                "",
                17,
                new Vector2(0.5f, 0.52f),
                new Color(0.85f, 0.94f, 1f)
            );

            statisticsContentText.alignment = TextAnchor.UpperLeft;
            statisticsContentText.rectTransform.anchorMin = new Vector2(0.10f, 0.20f);
            statisticsContentText.rectTransform.anchorMax = new Vector2(0.90f, 0.82f);
            statisticsContentText.rectTransform.offsetMin = Vector2.zero;
            statisticsContentText.rectTransform.offsetMax = Vector2.zero;

            CreateButton(
                statisticsPanelObj.transform,
                "XÓA THÀNH TÍCH",
                new Vector2(0.30f, 0.08f),
                new Color(0.48f, 0.08f, 0.12f, 0.98f),
                ClearStatistics,
                new Vector2(260, 48)
            );

            CreateButton(
                statisticsPanelObj.transform,
                "ĐÓNG",
                new Vector2(0.70f, 0.08f),
                new Color(0.03f, 0.30f, 0.48f, 0.98f),
                HideStatistics,
                new Vector2(260, 48)
            );

            statisticsPanelObj.SetActive(false);
        }

        public void ShowStatistics()
        {
            if (statisticsPanelObj == null)
                return;

            RefreshStatisticsUI();

            statisticsPanelObj.SetActive(true);
        }

        public void HideStatistics()
        {
            if (statisticsPanelObj != null)
                statisticsPanelObj.SetActive(false);
        }

        private void RefreshStatisticsUI()
        {
            if (statisticsContentText == null)
                return;

            bool isSolo = selectedMode == RaceMode.SoloFreeRoam;

            System.Text.StringBuilder builder =
                new System.Text.StringBuilder();

            if (statisticsTitleText != null)
            {
                statisticsTitleText.text = isSolo
                    ? "THÀNH TÍCH - SOLO FREE ROAM"
                    : "THÀNH TÍCH - ĐUA 1 VS 3 BOT";
            }

            if (isSolo)
            {
                ModeStatistics solo = statistics.solo;

                builder.AppendLine("Số lượt chơi: " + solo.totalPlays);
                builder.AppendLine("Thời gian gần nhất: " +
                    FormatLongTime(solo.lastDuration));
                builder.AppendLine("Phiên chơi lâu nhất: " +
                    FormatLongTime(solo.longestSession));
                builder.AppendLine();
                builder.AppendLine("---------- LỊCH SỬ GẦN ĐÂY ----------");

                if (solo.history.Count == 0)
                    builder.AppendLine("Chưa có lượt chơi.");
                else
                {
                    int count = Mathf.Min(5, solo.history.Count);

                    for (int i = 0; i < count; i++)
                    {
                        RaceRecord record = solo.history[i];

                        builder.AppendLine(
                            record.date + " | " +
                            FormatLongTime(record.duration)
                        );
                    }
                }
            }
            else
            {
                ModeStatistics race = statistics.race;

                builder.AppendLine("Số lượt đua: " + race.totalPlays);
                builder.AppendLine("Số trận thắng: " + race.wins);
                builder.AppendLine("Số trận thua: " + race.losses);
                builder.AppendLine("Thời gian gần nhất: " +
                    FormatTime(race.lastDuration));

                builder.AppendLine(
                    "Thời gian thắng tốt nhất: " +
                    (race.bestTime > 0f
                        ? FormatTime(race.bestTime)
                        : "--:--.--")
                );

                builder.AppendLine();
                builder.AppendLine("---------- LỊCH SỬ GẦN ĐÂY ----------");

                if (race.history.Count == 0)
                    builder.AppendLine("Chưa có trận đấu.");
                else
                {
                    int count = Mathf.Min(5, race.history.Count);

                    for (int i = 0; i < count; i++)
                    {
                        RaceRecord record = race.history[i];

                        builder.AppendLine(
                            record.date + " | " +
                            record.result + " | " +
                            FormatTime(record.duration)
                        );
                    }
                }
            }

            statisticsContentText.text = builder.ToString();
        }

        // =========================================================
        // UI HELPERS
        // =========================================================

        private void AddOutline(
            GameObject target,
            Color color,
            float thickness)
        {
            Outline outline = target.AddComponent<Outline>();
            outline.effectColor = color;
            outline.effectDistance = new Vector2(thickness, -thickness);
        }

        private Text CreateMenuLabel(
            Transform parent,
            string content,
            int fontSize,
            Vector2 anchor,
            Color color,
            FontStyle style)
        {
            GameObject go = new GameObject("Menu_Label");
            go.transform.SetParent(parent, false);

            Text text = go.AddComponent<Text>();

            text.font =
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;

            RectTransform rect = go.GetComponent<RectTransform>();

            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(370, 45);

            return text;
        }

        private Text CreateLabel(
            Transform parent,
            string content,
            int fontSize,
            Vector2 anchor,
            Color color)
        {
            GameObject go = new GameObject("Label");
            go.transform.SetParent(parent, false);

            Text text = go.AddComponent<Text>();

            text.font =
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;

            RectTransform rect = go.GetComponent<RectTransform>();

            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = new Vector2(700, 50);

            return text;
        }

        private Text CreateMenuButton(
            Transform parent,
            string label,
            Vector2 anchor,
            Color bgColor,
            UnityEngine.Events.UnityAction onClick,
            bool isStartButton = false,
            Vector2? customSize = null)
        {
            GameObject go = new GameObject("Menu_Button");
            go.transform.SetParent(parent, false);

            Image image = go.AddComponent<Image>();
            bgColor.a = isStartButton
                ? Mathf.Max(menuButtonAlpha, 0.88f)
                : menuButtonAlpha;
            image.color = bgColor;

            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            ColorBlock colors = button.colors;

            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.65f, 0.92f, 1f);
            colors.pressedColor = new Color(0.35f, 0.72f, 0.88f);
            colors.selectedColor = new Color(0.8f, 0.95f, 1f);
            colors.fadeDuration = 0.12f;

            button.colors = colors;

            RectTransform rect = go.GetComponent<RectTransform>();

            float heightFraction = customSize.HasValue ? customSize.Value.y : 0.095f;

            rect.anchorMin = new Vector2(0.08f, anchor.y - heightFraction * 0.5f);
            rect.anchorMax = new Vector2(0.92f, anchor.y + heightFraction * 0.5f);
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            AddOutline(
                go,
                new Color(0.05f, 0.72f, 1f, 0.55f),
                1.2f
            );

            Text labelText = CreateMenuLabel(
                go.transform,
                label,
                isStartButton ? 18 : 15,
                new Vector2(0.5f, 0.5f),
                Color.white,
                FontStyle.Bold
            );

            RectTransform labelRect = labelText.rectTransform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;

            return labelText;
        }

        private Text CreateButton(
            Transform parent,
            string label,
            Vector2 anchor,
            Color bgColor,
            UnityEngine.Events.UnityAction onClick,
            Vector2? customSize = null)
        {
            GameObject go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);

            Image image = go.AddComponent<Image>();
            bgColor.a = Mathf.Min(bgColor.a, menuButtonAlpha);
            image.color = bgColor;

            Button button = go.AddComponent<Button>();
            button.targetGraphic = image;
            button.onClick.AddListener(onClick);

            ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.7f, 0.92f, 1f);
            colors.pressedColor = new Color(0.35f, 0.7f, 0.85f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;

            RectTransform rect = go.GetComponent<RectTransform>();

            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = customSize.HasValue
                ? customSize.Value
                : new Vector2(340, 52);

            AddOutline(
                go,
                new Color(0.05f, 0.72f, 1f, 0.75f),
                1.5f
            );

            return CreateLabel(
                go.transform,
                label,
                15,
                new Vector2(0.5f, 0.5f),
                Color.white
            );
        }
    }
}