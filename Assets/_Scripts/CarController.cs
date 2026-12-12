using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ApexCircuitVR
{
    [RequireComponent(typeof(Rigidbody))]
    public class CarController : MonoBehaviour
    {
        [Header("Wheel Colliders")]
        public WheelCollider wheelFL;
        public WheelCollider wheelFR;
        public WheelCollider wheelRL;
        public WheelCollider wheelRR;

        [Header("Wheel Meshes")]
        public Transform meshFL;
        public Transform meshFR;
        public Transform meshRL;
        public Transform meshRR;

        [Header("Arcade-Sim Easy Driving Settings")]
        public float maxMotorTorque = 2400f;
        public float maxBrakeTorque = 5500f;
        public float maxSteerAngle = 32f;
        public float steerSpeed = 10f;
        public float topSpeedKmh = 185f;
        public float downforce = 140f;
        public float steerAssistStrength = 4.5f;

        [Header("Audio & FX")]
        public AudioSource engineAudio;
        public AudioSource skidAudio;
        public ParticleSystem dustParticles;

        [Header("References")]
        public CheckpointManager checkpointManager;

        private Rigidbody rb;
        private float currentSteerAngle;
        private float throttleInput;
        private float steerInput;
        private bool handbrakeInput;
        private int offRoadContacts;
        private bool vrResetHeld;

        public float CurrentSpeedKmh => rb != null ? rb.linearVelocity.magnitude * 3.6f : 0f;
        public float NormalizedSpeed => Mathf.Clamp01(CurrentSpeedKmh / Mathf.Max(1f, topSpeedKmh));
        public bool IsOffRoad => offRoadContacts > 0;

        public int CurrentGear
        {
            get
            {
                if (rb == null) return 0;
                float fwd = Vector3.Dot(rb.linearVelocity, transform.forward);
                if (fwd < -1.0f) return -1;
                float spd = CurrentSpeedKmh;
                if (spd < 3f) return 1;
                if (spd < 42f) return 1;
                if (spd < 78f) return 2;
                if (spd < 115f) return 3;
                if (spd < 150f) return 4;
                return 5;
            }
        }

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.centerOfMass = new Vector3(0f, -0.45f, 0.1f);
            rb.angularDamping = 2.2f;
            SetupEasyGrip();
        }

        private void SetupEasyGrip()
        {
            WheelCollider[] wheels = { wheelFL, wheelFR, wheelRL, wheelRR };
            foreach (var w in wheels)
            {
                if (w == null) continue;
                WheelFrictionCurve fwd = w.forwardFriction;
                fwd.stiffness = 2.1f;
                w.forwardFriction = fwd;

                WheelFrictionCurve side = w.sidewaysFriction;
                side.stiffness = 2.4f;
                w.sidewaysFriction = side;
            }
        }

        private void Update()
        {
            ReadInputs();
            UpdateWheelVisuals();
            UpdateEngineAudio();
        }

        private void FixedUpdate()
        {
            ApplyMotorAndSteering();
            ApplyEasyDrivingAssist();
        }

        private void ReadInputs()
        {
            float kbThrottle = 0f;
            float kbSteer = 0f;
            bool kbBrake = false;

            if (Keyboard.current != null)
            {
                if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) kbThrottle += 1f;
                if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) kbThrottle -= 1f;
                if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) kbSteer -= 1f;
                if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) kbSteer += 1f;
                kbBrake = Keyboard.current.spaceKey.isPressed;

                if (Keyboard.current.rKey.wasPressedThisFrame)
                    ResetToCheckpoint();
            }

            float gpThrottle = 0f;
            float gpSteer = 0f;
            bool gpBrake = false;

            if (Gamepad.current != null)
            {
                gpThrottle = Gamepad.current.rightTrigger.ReadValue() - Gamepad.current.leftTrigger.ReadValue();
                gpSteer = Gamepad.current.leftStick.x.ReadValue();
                gpBrake = Gamepad.current.buttonSouth.isPressed;
                if (Gamepad.current.buttonNorth.wasPressedThisFrame)
                    ResetToCheckpoint();
            }

            float xrThrottle = 0f;
            float xrSteer = 0f;
            bool xrBrake = false;
            ReadXRControllerInputs(ref xrThrottle, ref xrSteer, ref xrBrake);

            throttleInput = Mathf.Clamp(kbThrottle + gpThrottle + xrThrottle, -1f, 1f);
            steerInput = Mathf.Clamp(kbSteer + gpSteer + xrSteer, -1f, 1f);
            handbrakeInput = kbBrake || gpBrake || xrBrake;
        }

        private void ReadXRControllerInputs(ref float throttle, ref float steer, ref bool brake)
        {
            var rightDevices = new List<UnityEngine.XR.InputDevice>();
            UnityEngine.XR.InputDevices.GetDevicesAtXRNode(UnityEngine.XR.XRNode.RightHand, rightDevices);
            foreach (var dev in rightDevices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float trig) && trig > 0.05f)
                    throttle += trig;
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool aBtn) && aBtn)
                    brake = true;
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.secondaryButton, out bool bBtn))
                {
                    if (bBtn && !vrResetHeld)
                    {
                        vrResetHeld = true;
                        ResetToCheckpoint();
                    }
                    else if (!bBtn)
                    {
                        vrResetHeld = false;
                    }
                }
            }

            var leftDevices = new List<UnityEngine.XR.InputDevice>();
            UnityEngine.XR.InputDevices.GetDevicesAtXRNode(UnityEngine.XR.XRNode.LeftHand, leftDevices);
            foreach (var dev in leftDevices)
            {
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.trigger, out float trig) && trig > 0.05f)
                    throttle -= trig;
                if (dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primary2DAxis, out Vector2 stick) && Mathf.Abs(stick.x) > 0.08f)
                    steer += stick.x;
            }
        }

        private void ApplyMotorAndSteering()
        {
            if (wheelFL == null || wheelFR == null || wheelRL == null || wheelRR == null) return;

            float speed = CurrentSpeedKmh;
            float speedFactor = Mathf.Clamp01(speed / topSpeedKmh);
            float dynamicMaxSteer = Mathf.Lerp(maxSteerAngle, maxSteerAngle * 0.52f, speedFactor);
            float targetSteer = steerInput * dynamicMaxSteer;

            currentSteerAngle = Mathf.Lerp(currentSteerAngle, targetSteer, Time.fixedDeltaTime * steerSpeed);
            wheelFL.steerAngle = currentSteerAngle;
            wheelFR.steerAngle = currentSteerAngle;

            float surfaceGrip = IsOffRoad ? 0.65f : 1.0f;
            float forwardVel = Vector3.Dot(rb.linearVelocity, transform.forward);

            float motor = 0f;
            float brake = 0f;

            if (handbrakeInput)
            {
                brake = maxBrakeTorque;
            }
            else if (throttleInput > 0.05f)
            {
                if (forwardVel < -1.5f)
                    brake = maxBrakeTorque * 0.9f;
                else if (speed < topSpeedKmh * surfaceGrip)
                    motor = throttleInput * maxMotorTorque * surfaceGrip;
            }
            else if (throttleInput < -0.05f)
            {
                if (forwardVel > 1.5f)
                    brake = maxBrakeTorque * 0.9f;
                else if (speed < 55f)
                    motor = throttleInput * (maxMotorTorque * 0.65f);
            }
            else
            {
                brake = 380f;
            }

            wheelFL.motorTorque = motor * 0.45f;
            wheelFR.motorTorque = motor * 0.45f;
            wheelRL.motorTorque = motor * 0.55f;
            wheelRR.motorTorque = motor * 0.55f;

            wheelFL.brakeTorque = brake;
            wheelFR.brakeTorque = brake;
            wheelRL.brakeTorque = brake;
            wheelRR.brakeTorque = brake;
        }

        private void ApplyEasyDrivingAssist()
        {
            float speedMs = rb.linearVelocity.magnitude;
            rb.AddForce(-transform.up * downforce * speedMs);

            Vector3 localVel = transform.InverseTransformDirection(rb.linearVelocity);
            localVel.x = Mathf.Lerp(localVel.x, 0f, Time.fixedDeltaTime * 7.5f);
            rb.linearVelocity = transform.TransformDirection(localVel);

            if (speedMs > 2.5f && Mathf.Abs(steerInput) > 0.05f)
            {
                float turnSign = Vector3.Dot(rb.linearVelocity, transform.forward) >= 0f ? 1f : -1f;
                rb.AddTorque(Vector3.up * (steerInput * turnSign * steerAssistStrength * rb.mass), ForceMode.Force);
            }
        }

        private void UpdateWheelVisuals()
        {
            SyncWheelPose(wheelFL, meshFL);
            SyncWheelPose(wheelFR, meshFR);
            SyncWheelPose(wheelRL, meshRL);
            SyncWheelPose(wheelRR, meshRR);
        }

        private void SyncWheelPose(WheelCollider col, Transform mesh)
        {
            if (col == null || mesh == null) return;
            col.GetWorldPose(out Vector3 pos, out Quaternion rot);
            mesh.SetPositionAndRotation(pos, rot);
        }

        private void UpdateEngineAudio()
        {
            if (engineAudio != null)
            {
                float speedRatio = Mathf.Clamp01(CurrentSpeedKmh / topSpeedKmh);
                engineAudio.pitch = Mathf.Lerp(0.75f, 2.25f, speedRatio);
            }

            if (dustParticles != null)
            {
                var emission = dustParticles.emission;
                emission.enabled = IsOffRoad && CurrentSpeedKmh > 10f;
            }
        }

        public void ResetToCheckpoint()
        {
            if (checkpointManager != null)
                checkpointManager.RespawnAtLastCheckpoint(transform, rb);
        }

        public void ResetCar() => ResetToCheckpoint();

        public void FullResetToStart(Vector3 pos, Quaternion rot)
        {
            offRoadContacts = 0;
            currentSteerAngle = 0f;
            throttleInput = 0f;
            steerInput = 0f;
            handbrakeInput = false;

            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
                rb.position = pos;
                rb.rotation = rot;
            }
            transform.SetPositionAndRotation(pos, rot);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("OffRoad_Zone") || other.CompareTag("OffRoad"))
                offRoadContacts++;
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.CompareTag("OffRoad_Zone") || other.CompareTag("OffRoad"))
                offRoadContacts = Mathf.Max(0, offRoadContacts - 1);
        }
    }
}