using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif
using UnityEngine.EventSystems;

namespace ApexCircuitVR
{
    public class RaceUIManager : MonoBehaviour
    {
        [Header("Scene References")]
        public CarController carController;
        public CheckpointManager checkpointManager;
        public CameraAndVRRig cameraAndVRRig;
        public EnvironmentEffects environmentEffects;
        private RaceModeAndGarageManager garageManager;

        [Header("HUD Elements (Auto-Generated if Null)")]
        public Canvas screenHudCanvas;
        public Canvas worldVrHudCanvas;
        public Text speedText;
        public Text gearText;
        public Text rankText;
        public Text lapText;
        public Text currentLapTimeText;
        public Text bestLapTimeText;
        public Text wrongWayBanner;
        public Text offRoadBanner;

        [Header("VR World-Space HUD Texts")]
        public Text vrSpeedText;
        public Text vrGearText;
        public Text vrLapText;
        public Text vrTimerText;
        public Text vrAlertText;

        [Header("Race Summary Panel")]
        public GameObject summaryPanel;
        public Text summaryTitleText;
        public Text summaryStatsText;
        public Button restartButton;

        private bool isWrongWay;
        private bool isOffRoadWarning;
        private string offRoadMessage = string.Empty;

        private void Awake()
        {
            if (carController == null) carController = FindRef<CarController>();
            if (checkpointManager == null) checkpointManager = FindRef<CheckpointManager>();
            if (cameraAndVRRig == null) cameraAndVRRig = FindRef<CameraAndVRRig>();
            if (environmentEffects == null) environmentEffects = FindRef<EnvironmentEffects>();
            garageManager = FindRef<RaceModeAndGarageManager>();

            EnsureEventSystem();
            EnsureUIExists();
        }

        private void OnEnable()
        {
            if (checkpointManager != null)
            {
                checkpointManager.OnLapCompleted += HandleLapCompleted;
                checkpointManager.OnRaceFinished += HandleRaceFinished;
                checkpointManager.OnWrongWay += HandleWrongWay;
            }

            if (environmentEffects != null)
            {
                environmentEffects.OnBoundaryWarningChanged += HandleBoundaryWarning;
            }

            if (restartButton != null)
            {
                restartButton.onClick.RemoveAllListeners();
                restartButton.onClick.AddListener(RestartRace);
            }
        }

        private void OnDisable()
        {
            if (checkpointManager != null)
            {
                checkpointManager.OnLapCompleted -= HandleLapCompleted;
                checkpointManager.OnRaceFinished -= HandleRaceFinished;
                checkpointManager.OnWrongWay -= HandleWrongWay;
            }

            if (environmentEffects != null)
            {
                environmentEffects.OnBoundaryWarningChanged -= HandleBoundaryWarning;
            }
        }

        private void Start()
        {
            if (summaryPanel != null) summaryPanel.SetActive(false);
            if (wrongWayBanner != null) wrongWayBanner.gameObject.SetActive(false);
            if (offRoadBanner != null) offRoadBanner.gameObject.SetActive(false);
        }

        private void Update()
        {
            UpdateCanvasVisibility();
            UpdateTelemetryHUD();
            UpdateBlinkingAlerts();

            if (checkpointManager != null && checkpointManager.IsRaceFinished)
            {
#if ENABLE_INPUT_SYSTEM
                if (Keyboard.current != null && Keyboard.current.enterKey.wasPressedThisFrame)
                    RestartRace();
#else
                if (Input.GetKeyDown(KeyCode.Return))
                    RestartRace();
#endif
            }
        }

        private void UpdateCanvasVisibility()
        {
            bool vrActive = cameraAndVRRig != null && cameraAndVRRig.IsVRMode;
            bool inMenu = garageManager != null && garageManager.IsInMenu;
            if (screenHudCanvas != null) screenHudCanvas.enabled = !vrActive && !inMenu;
            if (worldVrHudCanvas != null) worldVrHudCanvas.enabled = vrActive;
        }

        private void UpdateTelemetryHUD()
        {
            int kmh = carController != null ? Mathf.RoundToInt(carController.CurrentSpeedKmh) : 0;
            string gearStr = "N";
            if (carController != null)
            {
                int g = carController.CurrentGear;
                gearStr = g < 0 ? "R" : (g == 0 ? "N" : g.ToString());
            }

            int totalRacers = checkpointManager != null ? Mathf.Max(1, checkpointManager.standings.Count) : 1;
            int myRank = checkpointManager != null ? checkpointManager.PlayerRank : 1;

            if (rankText != null)
                rankText.text = totalRacers > 1 ? $"POS  {myRank}/{totalRacers}" : "MODE  SOLO";

            string lapStr = checkpointManager != null
                ? $"LAP  {checkpointManager.CurrentLap}/{checkpointManager.TotalLaps}"
                : "LAP  1/3";

            string curTimeStr = checkpointManager != null
                ? $"TIME  {FormatTime(checkpointManager.CurrentLapTime)}"
                : "TIME  00:00.00";

            string bestTimeStr = (checkpointManager != null && checkpointManager.BestLapTime > 0f)
                ? $"BEST  {FormatTime(checkpointManager.BestLapTime)}"
                : "BEST  --:--.--";

            if (speedText != null) speedText.text = $"{kmh:000} <size=20>KM/H</size>";
            if (gearText != null) gearText.text = $"GEAR  {gearStr}";
            if (lapText != null) lapText.text = lapStr;
            if (currentLapTimeText != null) currentLapTimeText.text = curTimeStr;
            if (bestLapTimeText != null) bestLapTimeText.text = bestTimeStr;

            if (vrSpeedText != null) vrSpeedText.text = $"{kmh:000} KM/H";
            if (vrGearText != null) vrGearText.text = $"G:{gearStr}";
            if (vrLapText != null) vrLapText.text = lapStr;
            if (vrTimerText != null) vrTimerText.text = FormatTime(checkpointManager != null ? checkpointManager.CurrentLapTime : 0f);
        }

        private void UpdateBlinkingAlerts()
        {
            bool blinkOn = Mathf.Repeat(Time.time * 2.5f, 1f) < 0.65f;

            if (wrongWayBanner != null)
                wrongWayBanner.gameObject.SetActive(isWrongWay && blinkOn);

            if (offRoadBanner != null)
            {
                offRoadBanner.gameObject.SetActive(!isWrongWay && isOffRoadWarning && blinkOn);
                offRoadBanner.text = offRoadMessage;
            }

            if (vrAlertText != null)
            {
                if (isWrongWay && blinkOn)
                {
                    vrAlertText.gameObject.SetActive(true);
                    vrAlertText.text = "WRONG WAY!";
                    vrAlertText.color = Color.red;
                }
                else if (isOffRoadWarning && blinkOn)
                {
                    vrAlertText.gameObject.SetActive(true);
                    vrAlertText.text = offRoadMessage;
                    vrAlertText.color = Color.yellow;
                }
                else
                {
                    vrAlertText.gameObject.SetActive(false);
                }
            }
        }

        private void HandleLapCompleted(int lapNumber, float lapTime)
        {
            if (bestLapTimeText != null && checkpointManager != null && checkpointManager.BestLapTime > 0f)
                bestLapTimeText.text = $"BEST  {FormatTime(checkpointManager.BestLapTime)}";
        }

        private void HandleRaceFinished(float totalTime, float bestLap)
        {
            if (summaryPanel == null) return;
            summaryPanel.SetActive(true);

            int rank = checkpointManager != null ? checkpointManager.PlayerRank : 1;
            int earned = checkpointManager != null ? checkpointManager.LastEarnedScore : 0;
            int totalPts = checkpointManager != null ? checkpointManager.TotalSavedScore : earned;

            if (summaryTitleText != null)
                summaryTitleText.text = $"HOÀN THÀNH — HẠNG #{rank} (+{earned} ĐIỂM)";

            if (summaryStatsText != null && checkpointManager != null)
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"Tổng thời gian: {FormatTime(totalTime)}   |   Vòng nhanh nhất: {(bestLap > 0f ? FormatTime(bestLap) : "--:--.--")}");
                sb.AppendLine($"Tổng điểm tích lũy: {totalPts} PTS");
                sb.AppendLine("--------------------------------------------------");
                foreach (var s in checkpointManager.standings)
                {
                    sb.AppendLine($"#{s.rank}  {s.racerName,-16} |  {FormatTime(s.finishTime)}  |  +{s.score} điểm");
                }
                summaryStatsText.text = sb.ToString();
            }
        }

        private void HandleWrongWay(bool wrong) => isWrongWay = wrong;

        private void HandleBoundaryWarning(bool active, string message)
        {
            isOffRoadWarning = active;
            offRoadMessage = message;
        }

        public void RestartRace()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) seconds = 0f;
            int mins = Mathf.FloorToInt(seconds / 60f);
            int secs = Mathf.FloorToInt(seconds % 60f);
            int hundredths = Mathf.FloorToInt((seconds * 100f) % 100f);
            return $"{mins:00}:{secs:00}.{hundredths:00}";
        }

        private void EnsureEventSystem()
        {
#if UNITY_2023_1_OR_NEWER
            EventSystem es = FindFirstObjectByType<EventSystem>();
#else
            EventSystem es = FindObjectOfType<EventSystem>();
#endif
            if (es == null)
            {
                GameObject esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
                esObj.AddComponent<InputSystemUIInputModule>();
#else
                esObj.AddComponent<StandaloneInputModule>();
#endif
            }
        }

        private void EnsureUIExists()
        {
            Font font = GetDefaultFont();

            if (screenHudCanvas == null)
            {
                GameObject canvasGo = new GameObject("RaceHUD_ScreenSpace");
                screenHudCanvas = canvasGo.AddComponent<Canvas>();
                screenHudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
                screenHudCanvas.sortingOrder = 10;

                CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                canvasGo.AddComponent<GraphicRaycaster>();

                GameObject topLeft = CreatePanel(canvasGo.transform, "Panel_Timers",
                    new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(360f, 140f),
                    new Color(0.05f, 0.07f, 0.1f, 0.75f));

                rankText = CreateText(topLeft.transform, "Txt_Rank", "POS  1/4", font, 32, TextAnchor.UpperLeft,
                    new Vector2(18f, -12f), new Vector2(320f, 40f), new Color(0.35f, 0.90f, 1f));
                lapText = CreateText(topLeft.transform, "Txt_Lap", "LAP  1/3", font, 28, TextAnchor.UpperLeft,
                    new Vector2(18f, -54f), new Vector2(320f, 38f), new Color(1f, 0.85f, 0.25f));
                bestLapTimeText = CreateText(topLeft.transform, "Txt_BestTime", "BEST  --:--.--", font, 24, TextAnchor.UpperLeft,
                    new Vector2(18f, -96f), new Vector2(320f, 36f), new Color(0.6f, 0.95f, 0.7f));

                GameObject botRight = CreatePanel(canvasGo.transform, "Panel_Speedo",
                    new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-24f, 24f), new Vector2(330f, 130f),
                    new Color(0.05f, 0.07f, 0.1f, 0.75f));

                speedText = CreateText(botRight.transform, "Txt_Speed", "000 KM/H", font, 48, TextAnchor.MiddleRight,
                    new Vector2(-20f, -12f), new Vector2(290f, 65f), Color.white);
                speedText.supportRichText = true;
                gearText = CreateText(botRight.transform, "Txt_Gear", "GEAR  N", font, 28, TextAnchor.LowerRight,
                    new Vector2(-20f, -82f), new Vector2(290f, 36f), new Color(0.35f, 0.85f, 1f));

                wrongWayBanner = CreateCenteredText(canvasGo.transform, "Txt_WrongWay", "WRONG WAY!", font, 54,
                    new Vector2(0f, 180f), new Vector2(600f, 80f), new Color(1f, 0.2f, 0.2f));
                offRoadBanner = CreateCenteredText(canvasGo.transform, "Txt_OffRoad", "OFF-ROAD - RETURN TO TRACK", font, 34,
                    new Vector2(0f, 120f), new Vector2(720f, 60f), new Color(1f, 0.82f, 0.15f));

                summaryPanel = CreateCenteredPanel(canvasGo.transform, "Panel_Summary", new Vector2(680f, 430f),
                    new Color(0.04f, 0.06f, 0.09f, 0.94f));
                summaryTitleText = CreateCenteredText(summaryPanel.transform, "Txt_SummaryTitle", "HOÀN THÀNH CHẶNG ĐUA!", font, 32,
                    new Vector2(0f, 160f), new Vector2(640f, 55f), new Color(1f, 0.85f, 0.25f));
                summaryStatsText = CreateCenteredText(summaryPanel.transform, "Txt_SummaryStats", "", font, 22,
                    new Vector2(0f, 10f), new Vector2(620f, 210f), Color.white);

                GameObject btnGo = CreateCenteredPanel(summaryPanel.transform, "Btn_Restart", new Vector2(260f, 56f),
                    new Color(0.15f, 0.58f, 0.95f, 1f));
                btnGo.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -155f);
                restartButton = btnGo.AddComponent<Button>();
                restartButton.targetGraphic = btnGo.GetComponent<Image>();
                CreateCenteredText(btnGo.transform, "Txt_Restart", "ĐUA LẠI CHẶNG NÀY", font, 22,
                    Vector2.zero, new Vector2(240f, 48f), Color.white);
            }

            if (worldVrHudCanvas == null && carController != null)
            {
                GameObject vrCanvasGo = new GameObject("RaceHUD_WorldVR");
                vrCanvasGo.transform.SetParent(carController.transform, false);
                vrCanvasGo.transform.localPosition = new Vector3(0f, 1.05f, 0.88f);
                vrCanvasGo.transform.localRotation = Quaternion.Euler(14f, 0f, 0f);
                vrCanvasGo.transform.localScale = Vector3.one * 0.0018f;

                worldVrHudCanvas = vrCanvasGo.AddComponent<Canvas>();
                worldVrHudCanvas.renderMode = RenderMode.WorldSpace;
                RectTransform rt = vrCanvasGo.GetComponent<RectTransform>();
                rt.sizeDelta = new Vector2(460f, 180f);

                Image bg = vrCanvasGo.AddComponent<Image>();
                bg.color = new Color(0.04f, 0.06f, 0.1f, 0.82f);

                vrSpeedText = CreateText(vrCanvasGo.transform, "VR_Speed", "000 KM/H", font, 44, TextAnchor.UpperLeft,
                    new Vector2(20f, -15f), new Vector2(250f, 60f), Color.white);
                vrGearText = CreateText(vrCanvasGo.transform, "VR_Gear", "G:N", font, 34, TextAnchor.UpperRight,
                    new Vector2(-20f, -20f), new Vector2(140f, 50f), new Color(0.35f, 0.85f, 1f));
                vrLapText = CreateText(vrCanvasGo.transform, "VR_Lap", "LAP 1/3", font, 28, TextAnchor.LowerLeft,
                    new Vector2(20f, -95f), new Vector2(180f, 45f), new Color(1f, 0.85f, 0.25f));
                vrTimerText = CreateText(vrCanvasGo.transform, "VR_Timer", "00:00.00", font, 28, TextAnchor.LowerRight,
                    new Vector2(-20f, -95f), new Vector2(200f, 45f), Color.white);
                vrAlertText = CreateCenteredText(vrCanvasGo.transform, "VR_Alert", "", font, 32,
                    new Vector2(0f, -60f), new Vector2(420f, 45f), Color.red);
            }
        }

        private static Font GetDefaultFont()
        {
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (f != null) return f;
            f = Resources.GetBuiltinResource<Font>("Arial.ttf");
            if (f != null) return f;
            return Font.CreateDynamicFontFromOSFont("Arial", 24);
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax,
            Vector2 anchoredPos, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static GameObject CreateCenteredPanel(Transform parent, string name, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = size;
            Image img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static Text CreateText(Transform parent, string name, string content, Font font, int size,
            TextAnchor alignment, Vector2 anchoredPos, Vector2 sizeDelta, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            if (alignment == TextAnchor.UpperRight || alignment == TextAnchor.MiddleRight || alignment == TextAnchor.LowerRight)
            {
                rt.anchorMin = new Vector2(1f, 1f);
                rt.anchorMax = new Vector2(1f, 1f);
                rt.pivot = new Vector2(1f, 1f);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 1f);
                rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
            }
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = alignment;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static Text CreateCenteredText(Transform parent, string name, string content, Font font, int size,
            Vector2 anchoredPos, Vector2 sizeDelta, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;

            Text txt = go.AddComponent<Text>();
            txt.font = font;
            txt.text = content;
            txt.fontSize = size;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static T FindRef<T>() where T : Object
        {
#if UNITY_2023_1_OR_NEWER
            return FindFirstObjectByType<T>();
#else
            return FindObjectOfType<T>();
#endif
        }
    }
}