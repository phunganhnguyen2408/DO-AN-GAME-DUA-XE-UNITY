using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApexCircuitVR
{
    public class VRViewAndCockpitSwitcher : MonoBehaviour
    {
        [Header("VR & Cockpit Settings")]
        [Range(-0.5f, 0.5f)]
        public float vrSeatHeight = 0f;
        public bool forceVRCockpitMode = false;
        public bool trackingPositionSharing = true;

        [Header("References")]
        public CameraAndVRRig cameraAndVRRig;
        public Transform cockpitSeatAnchor;
        public Text vrButtonText;

        private Vector3 baseCockpitLocalPos;
        private bool hasSavedBasePos;

        private void Start()
        {
            if (cameraAndVRRig == null)
            {
#if UNITY_2023_1_OR_NEWER
                cameraAndVRRig = FindFirstObjectByType<CameraAndVRRig>();
#else
                cameraAndVRRig = FindObjectOfType<CameraAndVRRig>();
#endif
            }

            if (cockpitSeatAnchor == null && cameraAndVRRig != null)
            {
                cockpitSeatAnchor = cameraAndVRRig.cockpitSeatAnchor;
            }

            if (cockpitSeatAnchor != null)
            {
                baseCockpitLocalPos = cockpitSeatAnchor.localPosition;
                hasSavedBasePos = true;
            }

            EnsureVRButton();
            ApplySeatHeight();
            UpdateVRLabel();
        }

        private void Update()
        {
            bool f1Pressed = false;
#if ENABLE_INPUT_SYSTEM
            if (Keyboard.current != null) f1Pressed = Keyboard.current.f1Key.wasPressedThisFrame;
#else
            f1Pressed = Input.GetKeyDown(KeyCode.F1);
#endif
            if (f1Pressed) ToggleVRCockpitMode();
            UpdateVRLabel();
        }

        private void OnValidate()
        {
            if (Application.isPlaying) ApplySeatHeight();
        }

        public void ToggleVRCockpitMode()
        {
            if (cameraAndVRRig != null)
            {
                if (cameraAndVRRig.IsVRMode)
                {
                    cameraAndVRRig.RecenterVR();
                }
                else
                {
                    cameraAndVRRig.CycleDesktopView();
                }
            }
            UpdateVRLabel();
        }

        public void ApplySeatHeight()
        {
            if (cockpitSeatAnchor != null && hasSavedBasePos)
            {
                cockpitSeatAnchor.localPosition = baseCockpitLocalPos + Vector3.up * vrSeatHeight;
            }
        }

        private void UpdateVRLabel()
        {
            if (vrButtonText != null && cameraAndVRRig != null)
            {
                vrButtonText.text = $"{cameraAndVRRig.GetViewModeLabelVn()} [C]";
            }
        }

        private void EnsureVRButton()
        {
            if (vrButtonText != null) return;
            GameObject canvasObj = GameObject.Find("Apex_Mode_UI");
            if (canvasObj == null) return;

            GameObject go = new GameObject("Btn_VRMode");
            go.transform.SetParent(canvasObj.transform, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-150f, -120f);
            rt.sizeDelta = new Vector2(270f, 38f);
            Image img = go.AddComponent<Image>();
            img.color = new Color(0.14f, 0.36f, 0.72f, 0.92f);
            Button b = go.AddComponent<Button>();
            b.onClick.AddListener(ToggleVRCockpitMode);

            GameObject tGo = new GameObject("Text");
            tGo.transform.SetParent(go.transform, false);
            RectTransform trt = tGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            vrButtonText = tGo.AddComponent<Text>();
            vrButtonText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            vrButtonText.fontSize = 14;
            vrButtonText.alignment = TextAnchor.MiddleCenter;
            vrButtonText.color = Color.white;
        }
    }
}