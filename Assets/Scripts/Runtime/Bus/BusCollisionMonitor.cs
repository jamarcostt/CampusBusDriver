using System;
using UnityEngine;

namespace CampusBusDriver.Runtime.Bus
{
    /// <summary>
    /// Monitor de colisiones físicas del autobús contra obstáculos reales (EST-05, REP-06).
    /// Filtra triggers, autocontactos y superficies de suelo o calzada, aplicando umbral de
    /// velocidad relativa y debounce temporal antes de notificar un choque.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public class BusCollisionMonitor : MonoBehaviour
    {
        private static readonly string[] IgnoredSurfacePrefixes =
        {
            "Ways:highway",
            "Base-",
            "EXPORT_GOOGLE_SAT_WM",
            "Ground",
            "Road_"
        };

        [Header("Collision Filtering")]
        [Tooltip("Velocidad relativa mínima en m/s para considerar un impacto como colisión.")]
        [SerializeField] private float _minImpactSpeedMs = 1.2f;

        [Tooltip("Tiempo mínimo en segundos reales entre colisiones consecutivas registradas.")]
        [SerializeField] private float _collisionCooldownSeconds = 1.5f;

        private float _lastCollisionTime = float.NegativeInfinity;

        /// <summary>Velocidad relativa mínima de impacto en m/s.</summary>
        public float MinImpactSpeedMs
        {
            get => _minImpactSpeedMs;
            set => _minImpactSpeedMs = Mathf.Max(0f, value);
        }

        /// <summary>Cooldown de debounce entre colisiones en segundos reales.</summary>
        public float CollisionCooldownSeconds
        {
            get => _collisionCooldownSeconds;
            set => _collisionCooldownSeconds = Mathf.Max(0f, value);
        }

        /// <summary>Evento emitido al detectar una colisión válida contra un obstáculo, con descripción legible.</summary>
        public event Action<string> OnObstacleCollision;

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null || collision.collider == null || collision.collider.isTrigger)
            {
                return;
            }

            if (collision.gameObject == gameObject || collision.transform.IsChildOf(transform))
            {
                return;
            }

            string obstacleName = collision.gameObject.name;
            if (IsIgnoredGroundOrRoadSurface(obstacleName) || IsUpwardSupportContact(collision))
            {
                return;
            }

            if (collision.relativeVelocity.magnitude < _minImpactSpeedMs)
            {
                return;
            }

            float currentTime = Time.unscaledTime;
            if (currentTime - _lastCollisionTime < _collisionCooldownSeconds)
            {
                return;
            }

            _lastCollisionTime = currentTime;
            OnObstacleCollision?.Invoke(FormatObstacleDescription(obstacleName));
        }

        /// <summary>
        /// Simula una colisión contra un obstáculo para pruebas unitarias de EditMode.
        /// </summary>
        public void SimulateCollisionForTest(string obstacleName = "Obstacle")
        {
            OnObstacleCollision?.Invoke(FormatObstacleDescription(obstacleName));
        }

        private static bool IsIgnoredGroundOrRoadSurface(string objectName)
        {
            if (string.IsNullOrEmpty(objectName))
            {
                return false;
            }

            for (int i = 0; i < IgnoredSurfacePrefixes.Length; i++)
            {
                if (objectName.StartsWith(IgnoredSurfacePrefixes[i], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsUpwardSupportContact(Collision collision)
        {
            int contactCount = collision.contactCount;
            if (contactCount <= 0)
            {
                return false;
            }

            Vector3 averageNormal = Vector3.zero;
            for (int i = 0; i < contactCount; i++)
            {
                averageNormal += collision.GetContact(i).normal;
            }

            averageNormal /= contactCount;
            if (averageNormal.sqrMagnitude <= 0.0001f)
            {
                return false;
            }

            averageNormal.Normalize();
            float lateralMagnitude = new Vector2(averageNormal.x, averageNormal.z).magnitude;
            return averageNormal.y > 0.65f && lateralMagnitude < 0.60f;
        }

        private static string FormatObstacleDescription(string obstacleName)
        {
            string label = string.IsNullOrWhiteSpace(obstacleName) ? "Obstáculo" : obstacleName;
            return $"Colisión con {label}";
        }
    }
}
