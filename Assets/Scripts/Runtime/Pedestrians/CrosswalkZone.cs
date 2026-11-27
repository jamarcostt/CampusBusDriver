using System.Collections.Generic;
using UnityEngine;
using CampusBusDriver.Runtime.NPCs;
using CampusBusDriver.Runtime.Session;

namespace CampusBusDriver.Runtime.Pedestrians
{
    /// <summary>
    /// Zona de paso de cebra que instancia y configura los peatones en cruce (JUG-16).
    /// </summary>
    [DisallowMultipleComponent]
    public class CrosswalkZone : MonoBehaviour
    {
        private static readonly Color[] PedestrianPalette =
        {
            new Color32(0xD3, 0x54, 0x00, 255),
            new Color32(0x29, 0x80, 0xB9, 255),
            new Color32(0x27, 0xAE, 0x60, 255),
            new Color32(0x8E, 0x44, 0xAD, 255)
        };

        [Header("Crosswalk Endpoints")]
        [Tooltip("Extremo inicial del paso de cebra (en local si Use Local Offsets es verdadero, o en mundo).")]
        [SerializeField] private Vector3 _startCurbPoint = new Vector3(-5f, 0f, 0f);

        [Tooltip("Extremo opuesto del paso de cebra (en local si Use Local Offsets es verdadero, o en mundo).")]
        [SerializeField] private Vector3 _endCurbPoint = new Vector3(5f, 0f, 0f);

        [Tooltip("Si es verdadero, interpreta los extremos como offsets locales de este Transform.")]
        [SerializeField] private bool _useLocalOffsets = true;

        [Header("Pedestrians")]
        [Tooltip("Cantidad de peatones generados en este paso de cebra.")]
        [SerializeField] private int _pedestrianCount = 1;

        [Tooltip("Si es verdadero, el primer peatón comienza esperando en el bordillo opuesto.")]
        [SerializeField] private bool _startAtOppositeCurb;

        [Header("Visuals & Session")]
        [Tooltip("Prefab opcional del NPC low-poly. Si es nulo se crea procedimentalmente.")]
        [SerializeField] private GameObject _npcPrefab;

        [Tooltip("Material fallback del torso.")]
        [SerializeField] private Material _torsoMaterial;

        [Tooltip("Material fallback de la cabeza.")]
        [SerializeField] private Material _skinMaterial;

        [Tooltip("Controlador de sesión. Se resuelve automáticamente si es nulo.")]
        [SerializeField] private ShiftSessionController _sessionController;

        private readonly List<CrossingPedestrianController> _spawnedPedestrians = new List<CrossingPedestrianController>();

        /// <summary>Peatones instanciados por esta zona.</summary>
        public IReadOnlyList<CrossingPedestrianController> SpawnedPedestrians => _spawnedPedestrians;

        /// <summary>Extremo inicial configurado.</summary>
        public Vector3 StartCurbPoint => _startCurbPoint;

        /// <summary>Extremo final configurado.</summary>
        public Vector3 EndCurbPoint => _endCurbPoint;

        /// <summary>Cantidad configurada de peatones.</summary>
        public int PedestrianCount => _pedestrianCount;

        /// <summary>
        /// Configura los parámetros del paso de cebra desde código o builders de escena.
        /// </summary>
        public void Configure(
            Vector3 startCurbPoint,
            Vector3 endCurbPoint,
            bool useLocalOffsets = true,
            int pedestrianCount = 1,
            bool startAtOppositeCurb = false,
            GameObject npcPrefab = null,
            Material torsoMaterial = null,
            Material skinMaterial = null,
            ShiftSessionController sessionController = null)
        {
            _startCurbPoint = startCurbPoint;
            _endCurbPoint = endCurbPoint;
            _useLocalOffsets = useLocalOffsets;
            _pedestrianCount = Mathf.Max(1, pedestrianCount);
            _startAtOppositeCurb = startAtOppositeCurb;
            _npcPrefab = npcPrefab;
            _torsoMaterial = torsoMaterial;
            _skinMaterial = skinMaterial;
            _sessionController = sessionController;
        }

        private void Start()
        {
            SpawnPedestrians();
        }

        /// <summary>
        /// Instancia los peatones del paso de cebra sobre los extremos configurados.
        /// </summary>
        public void SpawnPedestrians()
        {
            _spawnedPedestrians.RemoveAll(p => p == null);
            if (_spawnedPedestrians.Count > 0)
            {
                return;
            }

            if (_sessionController == null)
            {
                _sessionController = FindAnyObjectByType<ShiftSessionController>();
            }

            Vector3 worldStart = _useLocalOffsets ? transform.TransformPoint(_startCurbPoint) : _startCurbPoint;
            Vector3 worldEnd = _useLocalOffsets ? transform.TransformPoint(_endCurbPoint) : _endCurbPoint;

            Vector3 crossDirection = worldEnd - worldStart;
            crossDirection.y = 0f;
            if (crossDirection.sqrMagnitude < 0.0001f)
            {
                crossDirection = Vector3.forward;
            }
            crossDirection.Normalize();

            Vector3 sideDirection = Vector3.Cross(Vector3.up, crossDirection).normalized;
            int count = Mathf.Max(1, _pedestrianCount);

            for (int i = 0; i < count; i++)
            {
                float lateralOffset = (i - (count - 1) * 0.5f) * 1.0f;
                Vector3 pStart = worldStart + sideDirection * lateralOffset;
                Vector3 pEnd = worldEnd + sideDirection * lateralOffset;
                bool opposite = (i % 2 == 0) ? _startAtOppositeCurb : !_startAtOppositeCurb;
                Color torsoColor = PedestrianPalette[i % PedestrianPalette.Length];

                GameObject npcGo;
                if (_npcPrefab != null)
                {
                    npcGo = Instantiate(_npcPrefab, transform);
                    npcGo.name = $"Pedestrian_{gameObject.name}_{i}";
                }
                else
                {
                    npcGo = LowPolyNpcVisual.CreateBasicLowPolyNpc(
                        $"Pedestrian_{gameObject.name}_{i}",
                        transform,
                        _torsoMaterial,
                        _skinMaterial,
                        torsoColor);
                }

                LowPolyNpcVisual visual = npcGo.GetComponent<LowPolyNpcVisual>();
                if (visual != null)
                {
                    visual.SetTorsoColor(torsoColor);
                }

                CrossingPedestrianController controller = npcGo.GetComponent<CrossingPedestrianController>();
                if (controller == null)
                {
                    controller = npcGo.AddComponent<CrossingPedestrianController>();
                }

                controller.Configure(_sessionController, pStart, pEnd, opposite);
                _spawnedPedestrians.Add(controller);
            }
        }
    }
}
