using UnityEngine;

namespace CampusBusDriver.Runtime.Bus
{
    /// <summary>
    /// Controla los dos faros delanteros (<see cref="LightType.Spot"/>) del autobús
    /// en función del factor nocturno normalizado, garantizando la configuración sin sombras (TEC-01).
    /// </summary>
    [DisallowMultipleComponent]
    public class BusHeadlightsController : MonoBehaviour
    {
        private static readonly Vector3 LeftLocalPosition = new Vector3(-0.78f, 0.80f, 4.18f);
        private static readonly Vector3 RightLocalPosition = new Vector3(0.78f, 0.80f, 4.18f);
        private static readonly Quaternion HeadlightLocalRotation = Quaternion.Euler(4.5f, 0f, 0f);
        private static readonly Color HeadlightColor = new Color(1.0f, 0.96f, 0.86f);

        private const float SpotRange = 65f;
        private const float SpotAngle = 58f;
        private const float InnerSpotAngle = 30f;

        [SerializeField] private Light _leftSpotLight;
        [SerializeField] private Light _rightSpotLight;
        [SerializeField, Min(0f)] private float _maxSpotIntensity = 240f;

        private float _currentFactor01;
        private bool _initialized;

        /// <summary>Faro delantero izquierdo.</summary>
        public Light LeftSpotLight => _leftSpotLight;

        /// <summary>Faro delantero derecho.</summary>
        public Light RightSpotLight => _rightSpotLight;

        /// <summary>Factor nocturno actual aplicado [0, 1].</summary>
        public float CurrentNightFactor01 => _currentFactor01;

        private void Awake()
        {
            EnsureHeadlightsCreated();
            _initialized = false;
            SetNightFactor(0f);
        }

        /// <summary>
        /// Crea o reutiliza de forma idempotente los dos focos delanteros del autobús
        /// con la configuración obligatoria TEC-01.
        /// </summary>
        public void EnsureHeadlightsCreated()
        {
            _leftSpotLight = EnsureSpotLight(_leftSpotLight, "Headlight_Spot_L", LeftLocalPosition);
            _rightSpotLight = EnsureSpotLight(_rightSpotLight, "Headlight_Spot_R", RightLocalPosition);
        }

        /// <summary>
        /// Actualiza la intensidad y estado de los faros según el factor nocturno [0, 1].
        /// </summary>
        public void SetNightFactor(float factor01)
        {
            float clamped = Mathf.Clamp01(factor01);
            if (_initialized && Mathf.Abs(clamped - _currentFactor01) <= 0.005f)
            {
                return;
            }

            _initialized = true;
            _currentFactor01 = clamped;

            bool isActive = clamped > 0.01f;
            float intensity = isActive ? Mathf.Lerp(0f, _maxSpotIntensity, clamped) : 0f;

            ApplySpotState(_leftSpotLight, isActive, intensity);
            ApplySpotState(_rightSpotLight, isActive, intensity);
        }

        private Light EnsureSpotLight(Light existing, string childName, Vector3 localPosition)
        {
            Light spot = existing;
            if (spot == null)
            {
                Transform child = transform.Find(childName);
                if (child == null)
                {
                    GameObject go = new GameObject(childName);
                    go.transform.SetParent(transform, false);
                    child = go.transform;
                }

                spot = child.GetComponent<Light>();
                if (spot == null)
                {
                    spot = child.gameObject.AddComponent<Light>();
                }
            }

            Transform spotTransform = spot.transform;
            if (spotTransform.parent != transform)
            {
                spotTransform.SetParent(transform, false);
            }

            spotTransform.localPosition = localPosition;
            spotTransform.localRotation = HeadlightLocalRotation;

            spot.type = LightType.Spot;
            spot.shadows = LightShadows.None;
            spot.renderMode = LightRenderMode.Auto;
            spot.range = SpotRange;
            spot.spotAngle = SpotAngle;
            spot.innerSpotAngle = InnerSpotAngle;
            spot.color = HeadlightColor;

            return spot;
        }

        private static void ApplySpotState(Light spot, bool isActive, float intensity)
        {
            if (spot == null)
            {
                return;
            }

            spot.enabled = isActive;
            spot.intensity = intensity;
            if (isActive)
            {
                spot.shadows = LightShadows.None;
            }
        }
    }
}
