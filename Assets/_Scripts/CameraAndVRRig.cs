using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace ApexCircuitVR
{
    public class CameraAndVRRig : MonoBehaviour
    {
        public enum DesktopViewMode
        {
            ThirdPerson,
            Hood,
            Cockpit
        }

        [Header("Target & Anchors")]
        public Transform carTarget;
        public CarController carController;
        public Transform cockpitSeatAnchor;
        public Transform hoodCameraAnchor;

        [Header("Camera & VR Rig References")]
        public Camera mainCamera;
        public Transform vrOrigin;
        public Transform vrCameraOffset;

        [Header("Desktop 3rd-Person Settings")]
        public Vector3 thirdPersonOffset = new Vector3(0f, 3.1f, -6.6f);
        public Vector3 lookAheadOffset = new Vector3(0f, 1.15f, 6f);
        public float positionSmoothTime = 0.12f;
        public float rotationSmoothSpeed = 8f;
        public float baseFov = 62f;
        public float maxSpeedFov = 82f;

        [Header("Mode Status (Read Only)")]
        [SerializeField] private bool isVRMode;
        [SerializeField] private DesktopViewMode desktopViewMode = DesktopViewMode.ThirdPerson;
        public bool isGaragePreviewMode = false;

        public bool IsVRMode => isVRMode;
        public DesktopViewMode CurrentDesktopView => desktopViewMode;

        private Vector3 positionVelocity;
        private bool toggleCamLastFrame;
        private bool recenterLastFrame;
        private float previewAngle = 148f;
        private static readonly List<XRInputSubsystem> InputSubsystems = new List<XRInputSubsystem>();

        private void Awake()
        {
            if (mainCamera == null)
                mainCamera = Camera.main;

            if (carController == null && carTarget != null)
                carController = carTarget.GetComponent<CarController>();

            DetectAndApplyXRMode();
        }

        private void Start()
        {
            if (isVRMode)
            {
                SnapVROriginToCockpit();
                RecenterVR();
            }
            else
            {
                SnapDesktopCameraImmediate();
            }
        }

        private void Update()
        {
            bool xrNow = XRSettings.isDeviceActive;
            if (xrNow != isVRMode)
            {
                DetectAndApplyXRMode();
                if (isVRMode) RecenterVR();
            }

            ReadCameraInputs();
        }

        private void LateUpdate()
        {
            if (carTarget == null || mainCamera == null) return;

            if (isVRMode)
            {
                UpdateVRRig();
            }
            else if (isGaragePreviewMode)
            {
                UpdateGaragePreviewCamera();
            }
            else
            {
                UpdateDesktopCamera();
            }
        }

        private void UpdateGaragePreviewCamera()
        {
            previewAngle += Time.unscaledDeltaTime * 14f;
            float yaw = carTarget.eulerAngles.y + 145f + Mathf.Sin(previewAngle * 0.04f) * 24f;
            Quaternion rot = Quaternion.Euler(14f, yaw, 0f);
            Vector3 focus = carTarget.position + Vector3.up * 0.85f - carTarget.right * 0.95f;
            mainCamera.transform.position = focus - (rot * Vector3.forward) * 5.3f;
            mainCamera.transform.LookAt(carTarget.position + Vector3.up * 0.72f);
            mainCamera.fieldOfView = 55f;
        }

        private void DetectAndApplyXRMode()
        {
            isVRMode = XRSettings.isDeviceActive;

            if (isVRMode && vrOrigin != null)
            {
                if (mainCamera != null && mainCamera.transform.parent != vrCameraOffset && vrCameraOffset != null)
                {
                    mainCamera.transform.SetParent(vrCameraOffset, false);
                    mainCamera.transform.localPosition = Vector3.zero;
                    mainCamera.transform.localRotation = Quaternion.identity;
                }
                mainCamera.fieldOfView = baseFov;
            }
            else if (!isVRMode && mainCamera != null)
            {
                if (vrOrigin != null && mainCamera.transform.IsChildOf(vrOrigin))
                {
                    mainCamera.transform.SetParent(null, true);
                }
            }
        }

        private void ReadCameraInputs()
        {
            bool toggleCam = false;
            bool recenter = false;

#if ENABLE_INPUT_SYSTEM
            Keyboard kb = Keyboard.current;
            if (kb != null)
            {
                toggleCam = kb.cKey.isPressed;
                recenter = kb.vKey.isPressed;
            }
#else
            toggleCam = Input.GetKey(KeyCode.C);
            recenter = Input.GetKey(KeyCode.V);
#endif

            if (isVRMode)
            {
                UnityEngine.XR.InputDevice leftHand = InputDevices.GetDeviceAtXRNode(XRNode.LeftHand);
                if (leftHand.isValid && leftHand.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool lPrim))
                {
                    recenter |= lPrim;
                }
            }

            if (toggleCam && !toggleCamLastFrame && !isVRMode && !isGaragePreviewMode)
            {
                CycleDesktopView();
            }
            toggleCamLastFrame = toggleCam;

            if (recenter && !recenterLastFrame && isVRMode)
            {
                RecenterVR();
            }
            recenterLastFrame = recenter;
        }

        public void CycleDesktopView()
        {
            desktopViewMode = (DesktopViewMode)(((int)desktopViewMode + 1) % 3);
        }

        public string GetViewModeLabelVn()
        {
            return desktopViewMode switch
            {
                DesktopViewMode.Hood => "Góc nhìn: Nắp capo",
                DesktopViewMode.Cockpit => "Góc nhìn: Buồng lái",
                _ => "Góc nhìn: Sau xe"
            };
        }

        private void UpdateDesktopCamera()
        {
            if (desktopViewMode == DesktopViewMode.Hood)
            {
                Transform anchor = hoodCameraAnchor != null ? hoodCameraAnchor : cockpitSeatAnchor;
                if (anchor != null)
                {
                    mainCamera.transform.position = anchor.position;
                    mainCamera.transform.rotation = anchor.rotation;
                }
                mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, baseFov + 4f, Time.deltaTime * 6f);
                return;
            }

            if (desktopViewMode == DesktopViewMode.Cockpit)
            {
                Transform anchor = cockpitSeatAnchor != null ? cockpitSeatAnchor : hoodCameraAnchor;
                if (anchor != null)
                {
                    mainCamera.transform.position = anchor.position;
                    mainCamera.transform.rotation = anchor.rotation;
                }
                mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, baseFov + 8f, Time.deltaTime * 6f);
                return;
            }

            Vector3 desiredPos = carTarget.TransformPoint(thirdPersonOffset);
            desiredPos.y = Mathf.Max(desiredPos.y, carTarget.position.y + 1.4f);

            mainCamera.transform.position = Vector3.SmoothDamp(
                mainCamera.transform.position,
                desiredPos,
                ref positionVelocity,
                positionSmoothTime
            );

            Vector3 lookPoint = carTarget.TransformPoint(lookAheadOffset);
            Quaternion targetRot = Quaternion.LookRotation((lookPoint - mainCamera.transform.position).normalized, Vector3.up);
            mainCamera.transform.rotation = Quaternion.Slerp(
                mainCamera.transform.rotation,
                targetRot,
                Time.deltaTime * rotationSmoothSpeed
            );

            float speedRatio = carController != null ? carController.NormalizedSpeed : 0f;
            float desiredFov = Mathf.Lerp(baseFov, maxSpeedFov, speedRatio);
            mainCamera.fieldOfView = Mathf.Lerp(mainCamera.fieldOfView, desiredFov, Time.deltaTime * 5f);
        }

        private void UpdateVRRig()
        {
            SnapVROriginToCockpit();
        }

        private void SnapVROriginToCockpit()
        {
            if (vrOrigin == null || cockpitSeatAnchor == null) return;
            vrOrigin.position = cockpitSeatAnchor.position;
            vrOrigin.rotation = cockpitSeatAnchor.rotation;
        }

        private void SnapDesktopCameraImmediate()
        {
            if (carTarget == null || mainCamera == null) return;
            mainCamera.transform.position = carTarget.TransformPoint(thirdPersonOffset);
            Vector3 lookPoint = carTarget.TransformPoint(lookAheadOffset);
            mainCamera.transform.LookAt(lookPoint);
            mainCamera.fieldOfView = baseFov;
        }

        public void RecenterVR()
        {
            SubsystemManager.GetSubsystems(InputSubsystems);
            for (int i = 0; i < InputSubsystems.Count; i++)
            {
                InputSubsystems[i].TryRecenter();
            }

            if (vrCameraOffset != null && mainCamera != null)
            {
                Vector3 headLocalPos = mainCamera.transform.localPosition;
                vrCameraOffset.localPosition = -new Vector3(headLocalPos.x, headLocalPos.y, headLocalPos.z);
            }
        }
    }
}