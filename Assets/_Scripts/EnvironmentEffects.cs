using System;
using System.Collections.Generic;
using UnityEngine;

namespace ApexCircuitVR
{
    public class EnvironmentEffects : MonoBehaviour
    {
        [Serializable]
        public class DeerAgent
        {
            public Transform root;
            public Transform neckPivot;
            [HideInInspector] public Vector3 homePosition;
            [HideInInspector] public Vector3 walkTarget;
            [HideInInspector] public float stateTimer;
            [HideInInspector] public bool isWalking;
            [HideInInspector] public float phaseOffset;
        }

        [Header("Waterfall & Water")]
        public Renderer waterfallRenderer;
        public Renderer waterfallSecondaryRenderer;
        public Renderer waterfallCrestRenderer;
        public Renderer waterfallFoamRingRenderer;
        public float waterfallScrollSpeed = 1.6f;
        public ParticleSystem waterfallSplashParticles;
        public ParticleSystem waterfallMistParticles;
        public Renderer pondWaterRenderer;
        public Renderer riverWaterRenderer;
        public float waterRippleSpeed = 0.08f;
        public AudioSource waterfallAudioSource;

        [Header("Fauna & Flora")]
        public List<DeerAgent> deerAgents = new List<DeerAgent>();
        public float deerWanderRadius = 4.5f;
        public float deerWalkSpeed = 1.1f;
        public List<Transform> pineTreeCanopies = new List<Transform>();
        public float windSwaySpeed = 1.2f;
        public float windSwayAngle = 1.8f;

        [Header("Boundary & Off-Road Penalty")]
        public CarController playerCar;
        public float maxTrackBoundaryRadius = 112f;
        public float offRoadWarningDelay = 1.5f;
        public AudioSource ambientAudio;

        public event Action<bool, string> OnBoundaryWarningChanged;

        private Material waterfallMatInstance;
        private Material waterfallSecondaryMatInstance;
        private Material waterfallCrestMatInstance;
        private Material waterfallFoamRingMatInstance;
        private Material pondMatInstance;
        private Material riverMatInstance;
        private float offRoadDuration;
        private bool warningActive;

        private void Start()
        {
            if (waterfallRenderer != null)
                waterfallMatInstance = waterfallRenderer.material;

            if (waterfallSecondaryRenderer != null)
                waterfallSecondaryMatInstance = waterfallSecondaryRenderer.material;

            if (waterfallCrestRenderer != null)
                waterfallCrestMatInstance = waterfallCrestRenderer.material;

            if (waterfallFoamRingRenderer != null)
                waterfallFoamRingMatInstance = waterfallFoamRingRenderer.material;

            if (pondWaterRenderer != null)
                pondMatInstance = pondWaterRenderer.material;

            if (riverWaterRenderer != null)
                riverMatInstance = riverWaterRenderer.material;

            if (waterfallSplashParticles != null && !waterfallSplashParticles.isPlaying)
                waterfallSplashParticles.Play();

            if (waterfallMistParticles != null && !waterfallMistParticles.isPlaying)
                waterfallMistParticles.Play();

            for (int i = 0; i < deerAgents.Count; i++)
            {
                DeerAgent deer = deerAgents[i];
                if (deer.root == null) continue;
                deer.homePosition = deer.root.position;
                deer.walkTarget = deer.homePosition;
                deer.stateTimer = UnityEngine.Random.Range(1f, 4f);
                deer.phaseOffset = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            }

            if (playerCar == null)
            {
#if UNITY_2023_1_OR_NEWER
                playerCar = FindFirstObjectByType<CarController>();
#else
                playerCar = FindObjectOfType<CarController>();
#endif
            }

            SetupProceduralAmbientAudio();
            SetupWaterfallSpatialAudio();
        }

        private void Update()
        {
            AnimateWaterfallAndWater();
            AnimateDeer();
            AnimateWindSway();
            EvaluateOffRoadBoundary();
        }

        private void AnimateWaterfallAndWater()
        {
            float t = Time.time;

            if (waterfallMatInstance != null)
            {
                Vector2 offset = new Vector2(Mathf.Sin(t * 0.6f) * 0.015f, -t * waterfallScrollSpeed);
                SetTextureOffsetSafe(waterfallMatInstance, "_BaseMap", offset);
                SetTextureOffsetSafe(waterfallMatInstance, "_MainTex", offset);
                SetTextureOffsetSafe(waterfallMatInstance, "_BumpMap", new Vector2(0f, -t * waterfallScrollSpeed * 1.15f));
            }

            if (waterfallSecondaryMatInstance != null)
            {
                Vector2 foamOffset = new Vector2(Mathf.Cos(t * 0.9f) * 0.025f, -t * (waterfallScrollSpeed * 1.42f));
                SetTextureOffsetSafe(waterfallSecondaryMatInstance, "_BaseMap", foamOffset);
                SetTextureOffsetSafe(waterfallSecondaryMatInstance, "_MainTex", foamOffset);
            }

            if (waterfallCrestMatInstance != null)
            {
                Vector2 crestOffset = new Vector2(0f, -t * (waterfallScrollSpeed * 0.55f));
                SetTextureOffsetSafe(waterfallCrestMatInstance, "_BaseMap", crestOffset);
                SetTextureOffsetSafe(waterfallCrestMatInstance, "_MainTex", crestOffset);
            }

            if (waterfallFoamRingMatInstance != null && waterfallFoamRingRenderer != null)
            {
                float pulse = 1f + Mathf.Sin(t * 2.4f) * 0.045f;
                waterfallFoamRingRenderer.transform.localScale = new Vector3(pulse, 1f, pulse);
                SetTextureOffsetSafe(waterfallFoamRingMatInstance, "_BaseMap", new Vector2(t * 0.04f, -t * 0.08f));
            }

            if (pondMatInstance != null)
            {
                Vector2 ripple = new Vector2(Mathf.Sin(t * 0.5f) * 0.04f, t * waterRippleSpeed);
                SetTextureOffsetSafe(pondMatInstance, "_BaseMap", ripple);
                SetTextureOffsetSafe(pondMatInstance, "_BumpMap", new Vector2(-ripple.x * 1.3f, t * waterRippleSpeed * 1.4f));
            }

            if (riverMatInstance != null)
            {
                Vector2 riverFlow = new Vector2(Mathf.Sin(t * 0.4f) * 0.02f, -t * (waterRippleSpeed * 3.2f));
                SetTextureOffsetSafe(riverMatInstance, "_BaseMap", riverFlow);
                SetTextureOffsetSafe(riverMatInstance, "_BumpMap", riverFlow * 1.25f);
            }
        }

        private static void SetTextureOffsetSafe(Material mat, string propName, Vector2 offset)
        {
            if (mat.HasProperty(propName))
                mat.SetTextureOffset(propName, offset);
        }

        private void AnimateDeer()
        {
            for (int i = 0; i < deerAgents.Count; i++)
            {
                DeerAgent deer = deerAgents[i];
                if (deer.root == null) continue;

                deer.stateTimer -= Time.deltaTime;
                if (deer.stateTimer <= 0f)
                {
                    deer.isWalking = !deer.isWalking;
                    if (deer.isWalking)
                    {
                        Vector2 circle = UnityEngine.Random.insideUnitCircle * deerWanderRadius;
                        deer.walkTarget = deer.homePosition + new Vector3(circle.x, 0f, circle.y);
                        deer.stateTimer = UnityEngine.Random.Range(2.5f, 5f);
                    }
                    else
                    {
                        deer.stateTimer = UnityEngine.Random.Range(3f, 6.5f);
                    }
                }

                if (deer.isWalking)
                {
                    Vector3 toTarget = deer.walkTarget - deer.root.position;
                    toTarget.y = 0f;
                    if (toTarget.sqrMagnitude > 0.04f)
                    {
                        Quaternion targetRot = Quaternion.LookRotation(toTarget.normalized, Vector3.up);
                        deer.root.rotation = Quaternion.Slerp(deer.root.rotation, targetRot, Time.deltaTime * 3f);
                        deer.root.position += toTarget.normalized * (deerWalkSpeed * Time.deltaTime);
                    }
                    else
                    {
                        deer.isWalking = false;
                    }

                    if (deer.neckPivot != null)
                    {
                        Quaternion alertRot = Quaternion.Euler(-20f, 0f, 0f);
                        deer.neckPivot.localRotation = Quaternion.Slerp(deer.neckPivot.localRotation, alertRot, Time.deltaTime * 4f);
                    }
                }
                else if (deer.neckPivot != null)
                {
                    float grazeNod = Mathf.Sin(Time.time * 2.2f + deer.phaseOffset) * 12f + 42f;
                    Quaternion grazeRot = Quaternion.Euler(grazeNod, 0f, 0f);
                    deer.neckPivot.localRotation = Quaternion.Slerp(deer.neckPivot.localRotation, grazeRot, Time.deltaTime * 3f);
                }
            }
        }

        private void AnimateWindSway()
        {
            for (int i = 0; i < pineTreeCanopies.Count; i++)
            {
                Transform canopy = pineTreeCanopies[i];
                if (canopy == null) continue;

                float swayX = Mathf.Sin(Time.time * windSwaySpeed + i * 0.7f) * windSwayAngle;
                float swayZ = Mathf.Cos(Time.time * (windSwaySpeed * 0.85f) + i * 1.1f) * windSwayAngle;
                canopy.localRotation = Quaternion.Euler(swayX, 0f, swayZ);
            }
        }

        private void EvaluateOffRoadBoundary()
        {
            if (playerCar == null) return;

            Vector3 pos = playerCar.transform.position;
            float distFromCenter = new Vector2(pos.x, pos.z).magnitude;
            bool outOfBounds = distFromCenter > maxTrackBoundaryRadius;

            if (playerCar.IsOffRoad || outOfBounds)
            {
                offRoadDuration += Time.deltaTime;
                if (outOfBounds)
                {
                    SetWarning(true, "OUT OF BOUNDS! PRESS R TO RESET");
                    if (distFromCenter > maxTrackBoundaryRadius + 10f)
                    {
                        playerCar.ResetCar();
                        offRoadDuration = 0f;
                    }
                }
                else if (offRoadDuration >= offRoadWarningDelay)
                {
                    SetWarning(true, "OFF-ROAD - RETURN TO TRACK");
                }
            }
            else
            {
                offRoadDuration = 0f;
                SetWarning(false, string.Empty);
            }
        }

        private void SetWarning(bool active, string message)
        {
            if (warningActive == active && !active) return;
            warningActive = active;
            OnBoundaryWarningChanged?.Invoke(active, message);
        }

        private void SetupProceduralAmbientAudio()
        {
            if (ambientAudio == null)
            {
                ambientAudio = GetComponent<AudioSource>();
                if (ambientAudio == null)
                    ambientAudio = gameObject.AddComponent<AudioSource>();
            }

            ambientAudio.loop = true;
            ambientAudio.spatialBlend = 0f;
            ambientAudio.volume = 0.08f;

            if (ambientAudio.clip == null)
            {
                int sampleRate = 22050;
                int samples = sampleRate * 2;
                float[] noise = new float[samples];
                float prev = 0f;
                for (int i = 0; i < samples; i++)
                {
                    float white = UnityEngine.Random.Range(-1f, 1f);
                    prev = Mathf.Lerp(prev, white, 0.04f);
                    noise[i] = prev * 0.6f;
                }
                AudioClip clip = AudioClip.Create("AmbientWaterfallWind", samples, 1, sampleRate, false);
                clip.SetData(noise, 0);
                ambientAudio.clip = clip;
            }

            if (!ambientAudio.isPlaying)
                ambientAudio.Play();
        }

        private void SetupWaterfallSpatialAudio()
        {
            if (waterfallAudioSource == null) return;

            waterfallAudioSource.loop = true;
            waterfallAudioSource.spatialBlend = 1f;
            waterfallAudioSource.rolloffMode = AudioRolloffMode.Logarithmic;
            waterfallAudioSource.minDistance = 12f;
            waterfallAudioSource.maxDistance = 95f;
            waterfallAudioSource.volume = 0.52f;

            if (waterfallAudioSource.clip == null)
            {
                int sampleRate = 22050;
                int samples = sampleRate * 3;
                float[] data = new float[samples];
                float low = 0f;
                float mid = 0f;
                for (int i = 0; i < samples; i++)
                {
                    float white = UnityEngine.Random.Range(-1f, 1f);
                    low = Mathf.Lerp(low, white, 0.025f);
                    mid = Mathf.Lerp(mid, white, 0.16f);
                    float surge = 0.85f + 0.15f * Mathf.Sin((float)i / sampleRate * 2.1f);
                    data[i] = Mathf.Clamp((low * 0.75f + mid * 0.45f) * surge, -1f, 1f);
                }
                AudioClip clip = AudioClip.Create("WaterfallRoar3D", samples, 1, sampleRate, false);
                clip.SetData(data, 0);
                waterfallAudioSource.clip = clip;
            }

            if (!waterfallAudioSource.isPlaying)
                waterfallAudioSource.Play();
        }
    }
}
