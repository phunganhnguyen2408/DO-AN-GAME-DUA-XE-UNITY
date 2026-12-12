using System.Collections.Generic;
using UnityEngine;

namespace ApexCircuitVR
{
    [RequireComponent(typeof(Rigidbody))]
    public class AIBotController : MonoBehaviour
    {
        [Header("AI Settings")]
        public string botName = "Bot";
        public float maxSpeedKmh = 165f;
        public float motorTorque = 1900f;
        public float brakeTorque = 3200f;
        public float maxSteerAngle = 32f;
        public float waypointReachRadius = 8f;

        [Header("Wheel Colliders")]
        public WheelCollider wheelFL;
        public WheelCollider wheelFR;
        public WheelCollider wheelRL;
        public WheelCollider wheelRR;

        [Header("Wheel Visual Meshes")]
        public Transform meshFL;
        public Transform meshFR;
        public Transform meshRL;
        public Transform meshRR;

        [Header("Navigation")]
        public List<Transform> waypoints = new List<Transform>();
        public CheckpointManager checkpointManager;

        private Rigidbody rb;
        private int currentWaypointIndex = 0;
        private float stuckTimer = 0f;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.centerOfMass = new Vector3(0f, -0.45f, 0f);
        }

        private void FixedUpdate()
        {
            if (waypoints == null || waypoints.Count == 0) return;

            if (checkpointManager != null && checkpointManager.IsRaceFinished)
            {
                ApplyBrakes(brakeTorque * 0.5f);
                return;
            }

            DriveTowardsWaypoint();
            UpdateWheelVisuals();
            CheckIfStuck();
        }

        private void DriveTowardsWaypoint()
        {
            Transform targetWp = waypoints[currentWaypointIndex];
            if (targetWp == null) return;

            Vector3 toTarget = targetWp.position - transform.position;
            toTarget.y = 0f;

            if (toTarget.magnitude < waypointReachRadius)
            {
                currentWaypointIndex = (currentWaypointIndex + 1) % waypoints.Count;
                targetWp = waypoints[currentWaypointIndex];
            }

            Vector3 localTarget = transform.InverseTransformPoint(targetWp.position);
            float steerAngle = Mathf.Clamp(
                Mathf.Atan2(localTarget.x, Mathf.Max(0.1f, localTarget.z)) * Mathf.Rad2Deg,
                -maxSteerAngle,
                maxSteerAngle
            );

            if (wheelFL != null) wheelFL.steerAngle = steerAngle;
            if (wheelFR != null) wheelFR.steerAngle = steerAngle;

            float speedKmh = rb.linearVelocity.magnitude * 3.6f;
            float cornerFactor = 1f - Mathf.Clamp01(Mathf.Abs(steerAngle) / maxSteerAngle) * 0.45f;
            float targetSpeed = maxSpeedKmh * cornerFactor;

            if (speedKmh < targetSpeed)
            {
                ApplyMotor(motorTorque);
                ApplyBrakes(0f);
            }
            else
            {
                ApplyMotor(0f);
                ApplyBrakes(speedKmh > targetSpeed + 15f ? brakeTorque * 0.5f : 0f);
            }
        }

        private void ApplyMotor(float torque)
        {
            if (wheelRL != null) wheelRL.motorTorque = torque;
            if (wheelRR != null) wheelRR.motorTorque = torque;
        }

        private void ApplyBrakes(float torque)
        {
            if (wheelFL != null) wheelFL.brakeTorque = torque;
            if (wheelFR != null) wheelFR.brakeTorque = torque;
            if (wheelRL != null) wheelRL.brakeTorque = torque;
            if (wheelRR != null) wheelRR.brakeTorque = torque;
        }

        private void UpdateWheelVisuals()
        {
            UpdateSingleWheel(wheelFL, meshFL);
            UpdateSingleWheel(wheelFR, meshFR);
            UpdateSingleWheel(wheelRL, meshRL);
            UpdateSingleWheel(wheelRR, meshRR);
        }

        private void UpdateSingleWheel(WheelCollider col, Transform mesh)
        {
            if (col == null || mesh == null) return;
            col.GetWorldPose(out Vector3 pos, out Quaternion rot);
            mesh.position = pos;
            mesh.rotation = rot;
        }

        private void CheckIfStuck()
        {
            if (rb.linearVelocity.magnitude < 1.0f)
            {
                stuckTimer += Time.fixedDeltaTime;
                if (stuckTimer > 4.0f && waypoints.Count > 0)
                {
                    Transform wp = waypoints[currentWaypointIndex];
                    Transform nextWp = waypoints[(currentWaypointIndex + 1) % waypoints.Count];
                    transform.position = wp.position + Vector3.up * 0.5f;
                    Vector3 dir = nextWp.position - wp.position;
                    dir.y = 0f;
                    if (dir.sqrMagnitude > 0.01f)
                        transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                    stuckTimer = 0f;
                }
            }
            else
            {
                stuckTimer = 0f;
            }
        }
    }
}
