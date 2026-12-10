using System;
using System.Collections.Generic;
using UnityEngine;

namespace CampusBusDriver.Runtime.NPCs
{
    /// <summary>
    /// Componente visual para NPCs low-poly básicos sin piernas (cabeza y torso flotantes) (JUG-15, JUG-16).
    /// Anima la flotación vertical sinusoidal sobre el pivote, la inclinación de desplazamiento y el estado derribado.
    /// </summary>
    [DisallowMultipleComponent]
    public class LowPolyNpcVisual : MonoBehaviour
    {
        private readonly struct TorsoMaterialKey : IEquatable<TorsoMaterialKey>
        {
            public readonly Shader Shader;
            public readonly Color32 Color;

            public TorsoMaterialKey(Shader shader, Color32 color)
            {
                Shader = shader;
                Color = color;
            }

            public bool Equals(TorsoMaterialKey other)
            {
                return ReferenceEquals(Shader, other.Shader) &&
                       Color.r == other.Color.r &&
                       Color.g == other.Color.g &&
                       Color.b == other.Color.b &&
                       Color.a == other.Color.a;
            }

            public override bool Equals(object obj) => obj is TorsoMaterialKey other && Equals(other);

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = Shader != null ? Shader.GetHashCode() : 0;
                    hash = (hash * 397) ^ Color.r;
                    hash = (hash * 397) ^ Color.g;
                    hash = (hash * 397) ^ Color.b;
                    hash = (hash * 397) ^ Color.a;
                    return hash;
                }
            }
        }

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly Dictionary<TorsoMaterialKey, Material> s_sharedTorsoMaterials = new Dictionary<TorsoMaterialKey, Material>(16);
        private static int s_cachedMainCameraFrame = -1;
        private static UnityEngine.Camera s_cachedMainCamera;
        private static Shader s_fallbackTorsoShader;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            foreach (Material mat in s_sharedTorsoMaterials.Values)
            {
                if (mat != null)
                {
                    if (Application.isPlaying)
                    {
                        Destroy(mat);
                    }
                    else
                    {
                        DestroyImmediate(mat);
                    }
                }
            }

            s_sharedTorsoMaterials.Clear();
            s_cachedMainCameraFrame = -1;
            s_cachedMainCamera = null;
            s_fallbackTorsoShader = null;
        }

        [Header("Visual Hierarchy")]
        [Tooltip("Pivote flotante del cuerpo situado sobre el suelo.")]
        [SerializeField] private Transform _bodyPivot;

        [Tooltip("Renderer del torso al que se aplica el tinte por instancia.")]
        [SerializeField] private Renderer _torsoRenderer;

        [Tooltip("Renderer de la cabeza.")]
        [SerializeField] private Renderer _headRenderer;

        [Header("Floating & Motion Animation")]
        [Tooltip("Altura base de flotación del pivote del cuerpo en metros.")]
        [SerializeField] private float _baseFloatHeight = 0.30f;

        [Tooltip("Amplitud vertical del balanceo sinusoidal en metros.")]
        [SerializeField] private float _bobAmplitude = 0.06f;

        [Tooltip("Frecuencia angular de la flotación en rad/s.")]
        [SerializeField] private float _bobFrequency = 3.2f;

        [Tooltip("Inclinación hacia adelante en grados mientras se desplaza.")]
        [SerializeField] private float _moveTiltDegrees = 10f;

        [Header("Performance")]
        [SerializeField, Min(0f)] private float _animationCullDistanceMeters = 90f;

        private float _bobTimer;
        private bool _isMoving;
        private bool _isKnockedDown;

        /// <summary>Pivote flotante del cuerpo.</summary>
        public Transform BodyPivot => _bodyPivot;

        /// <summary>Renderer del torso.</summary>
        public Renderer TorsoRenderer => _torsoRenderer;

        /// <summary>Renderer de la cabeza.</summary>
        public Renderer HeadRenderer => _headRenderer;

        /// <summary>Indica si el NPC se está desplazando.</summary>
        public bool IsMoving => _isMoving;

        /// <summary>Indica si el NPC se encuentra derribado.</summary>
        public bool IsKnockedDown => _isKnockedDown;

        /// <summary>Multiplicador de velocidad del ciclo de caminata aplicado cuando está en movimiento.</summary>
        public float WalkCycleSpeedMultiplier { get; set; } = 1.0f;

        /// <summary>Distancia máxima respecto a la cámara principal para animar la pose.</summary>
        public float AnimationCullDistanceMeters
        {
            get => _animationCullDistanceMeters;
            set => _animationCullDistanceMeters = Mathf.Max(0f, value);
        }

        /// <summary>
        /// Enlaza las referencias visuales internas del NPC.
        /// </summary>
        public void ConfigureVisualParts(Transform bodyPivot, Renderer torsoRenderer, Renderer headRenderer)
        {
            _bodyPivot = bodyPivot;
            _torsoRenderer = torsoRenderer;
            _headRenderer = headRenderer;
        }

        /// <summary>
        /// Aplica el color del torso mediante una paleta estática de materiales compartidos compatible con SRP Batcher.
        /// </summary>
        public void SetTorsoColor(Color color)
        {
            if (_torsoRenderer == null)
            {
                return;
            }

            Material templateMat = _torsoRenderer.sharedMaterial;
            Shader shader = templateMat != null ? templateMat.shader : GetFallbackTorsoShader();
            if (shader == null)
            {
                return;
            }

            Color32 color32 = color;
            var key = new TorsoMaterialKey(shader, color32);
            if (!s_sharedTorsoMaterials.TryGetValue(key, out Material sharedMat) || sharedMat == null)
            {
                sharedMat = templateMat != null ? new Material(templateMat) : new Material(shader);
                sharedMat.name = $"LowPolyNpcTorso_{color32.r:X2}{color32.g:X2}{color32.b:X2}";
                sharedMat.hideFlags = HideFlags.DontSave;

                Color resolvedColor = color32;
                if (sharedMat.HasProperty(BaseColorId))
                {
                    sharedMat.SetColor(BaseColorId, resolvedColor);
                }

                if (sharedMat.HasProperty(ColorId))
                {
                    sharedMat.SetColor(ColorId, resolvedColor);
                }

                s_sharedTorsoMaterials[key] = sharedMat;
            }

            if (_torsoRenderer.sharedMaterial != sharedMat)
            {
                _torsoRenderer.sharedMaterial = sharedMat;
            }
        }

        private static Shader GetFallbackTorsoShader()
        {
            if (s_fallbackTorsoShader == null)
            {
                s_fallbackTorsoShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            }

            return s_fallbackTorsoShader;
        }

        /// <summary>
        /// Establece si el NPC está caminando o desplazándose.
        /// </summary>
        public void SetMoving(bool isMoving)
        {
            _isMoving = isMoving;
        }

        /// <summary>
        /// Establece si el NPC se encuentra derribado tras un atropello.
        /// </summary>
        public void SetKnockedDown(bool knockedDown)
        {
            _isKnockedDown = knockedDown;
        }

        private void Update()
        {
            if (_animationCullDistanceMeters > 0f && !_isKnockedDown)
            {
                UnityEngine.Camera mainCam = GetMainCameraCached();
                if (mainCam != null)
                {
                    Vector3 delta = transform.position - mainCam.transform.position;
                    if (delta.sqrMagnitude > _animationCullDistanceMeters * _animationCullDistanceMeters)
                    {
                        return;
                    }
                }
            }

            UpdateVisual(Time.deltaTime);
        }

        private static UnityEngine.Camera GetMainCameraCached()
        {
            int frame = Time.frameCount;
            if (s_cachedMainCameraFrame != frame)
            {
                s_cachedMainCameraFrame = frame;
                s_cachedMainCamera = UnityEngine.Camera.main;
            }

            return s_cachedMainCamera;
        }

        /// <summary>
        /// Actualiza la pose de flotación, balanceo y caída del pivote del cuerpo.
        /// </summary>
        public void UpdateVisual(float deltaTime)
        {
            if (_bodyPivot == null)
            {
                return;
            }

            if (_isKnockedDown)
            {
                _bodyPivot.localPosition = new Vector3(0f, _baseFloatHeight * 0.5f, 0f);
                _bodyPivot.localRotation = Quaternion.Euler(85f, 0f, 0f);
                return;
            }

            float phaseRate = _isMoving ? Mathf.Max(0.1f, WalkCycleSpeedMultiplier) : 1.0f;
            _bobTimer += Mathf.Max(0f, deltaTime) * _bobFrequency * phaseRate;

            float verticalY = _baseFloatHeight + Mathf.Sin(_bobTimer) * _bobAmplitude;
            float tiltX = _isMoving ? _moveTiltDegrees : 0f;
            float swayZ = Mathf.Cos(_bobTimer * 0.5f) * (_isMoving ? 4f : 1.5f);

            _bodyPivot.localPosition = new Vector3(0f, verticalY, 0f);
            _bodyPivot.localRotation = Quaternion.Euler(tiltX, 0f, swayZ);
        }

        /// <summary>
        /// Crea un GameObject de NPC low-poly básico sin piernas (cabeza y torso sobre BodyPivot flotante).
        /// </summary>
        public static GameObject CreateBasicLowPolyNpc(
            string name,
            Transform parent,
            Material torsoMat,
            Material skinMat,
            Color torsoColor)
        {
            GameObject root = new GameObject(string.IsNullOrEmpty(name) ? "LowPolyNpc" : name);
            if (parent != null)
            {
                root.transform.SetParent(parent, false);
            }
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;

            GameObject bodyPivot = new GameObject("BodyPivot");
            bodyPivot.transform.SetParent(root.transform, false);
            bodyPivot.transform.localPosition = new Vector3(0f, 0.30f, 0f);
            bodyPivot.transform.localRotation = Quaternion.identity;

            GameObject torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
            torso.name = "Torso";
            torso.transform.SetParent(bodyPivot.transform, false);
            torso.transform.localPosition = new Vector3(0f, 0.42f, 0f);
            torso.transform.localScale = new Vector3(0.48f, 0.72f, 0.30f);
            DestroyComponentSafe(torso.GetComponent<Collider>());
            Renderer torsoRenderer = torso.GetComponent<Renderer>();
            if (torsoMat != null && torsoRenderer != null)
            {
                torsoRenderer.sharedMaterial = torsoMat;
            }

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Cube);
            head.name = "Head";
            head.transform.SetParent(bodyPivot.transform, false);
            head.transform.localPosition = new Vector3(0f, 1.00f, 0f);
            head.transform.localScale = new Vector3(0.34f, 0.34f, 0.34f);
            DestroyComponentSafe(head.GetComponent<Collider>());
            Renderer headRenderer = head.GetComponent<Renderer>();
            if (skinMat != null && headRenderer != null)
            {
                headRenderer.sharedMaterial = skinMat;
            }

            LowPolyNpcVisual visual = root.AddComponent<LowPolyNpcVisual>();
            visual.ConfigureVisualParts(bodyPivot.transform, torsoRenderer, headRenderer);
            visual.SetTorsoColor(torsoColor);

            return root;
        }

        private static void DestroyComponentSafe(Component component)
        {
            if (component == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(component);
            }
            else
            {
                DestroyImmediate(component);
            }
        }
    }
}
