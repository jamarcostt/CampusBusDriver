using System;
using UnityEngine;
using CampusBusDriver.Core.Economy;

namespace CampusBusDriver.Runtime.Bus
{
    /// <summary>
    /// Visualizador en escena de los cosméticos equipados del autobús (ECO-12):
    /// aplica pinturas sobre los renderers de carrocería mediante <see cref="MaterialPropertyBlock"/>
    /// y gestiona el visual ligero del accesorio bajo <c>AccessoryMount</c>.
    /// </summary>
    [DisallowMultipleComponent]
    public class BusCosmeticsVisualizer : MonoBehaviour
    {
        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorShaderId = Shader.PropertyToID("_Color");

        [Header("Paint Visuals")]
        [Tooltip("Renderers principales de la carrocería sobre los que se aplica el color primario.")]
        [SerializeField] private Renderer[] _paintRenderers;

        [Tooltip("Renderers secundarios opcionales (franjas/detalles) sobre los que se aplica el color secundario.")]
        [SerializeField] private Renderer[] _secondaryPaintRenderers;

        [Header("Accessory Visuals")]
        [Tooltip("Transform de montaje para los accesorios del autobús. Se crea o busca 'AccessoryMount' si es nulo.")]
        [SerializeField] private Transform _accessoryMount;

        private MaterialPropertyBlock _propertyBlock;
        private GameObject _activeAccessoryObject;

        /// <summary>Identificador de la pintura aplicada actualmente.</summary>
        public string AppliedPaintId { get; private set; }

        /// <summary>Identificador del accesorio aplicado actualmente.</summary>
        public string AppliedAccessoryId { get; private set; }

        /// <summary>Color primario de Unity aplicado a la carrocería.</summary>
        public Color AppliedPrimaryColor { get; private set; } = Color.white;

        /// <summary>Color secundario de Unity aplicado a los detalles.</summary>
        public Color AppliedSecondaryColor { get; private set; } = Color.white;

        /// <summary>Clave visual del accesorio activo aplicada bajo <c>AccessoryMount</c>.</summary>
        public string AppliedVisualKey { get; private set; }

        /// <summary>Contenedor de montaje donde se activan o crean los accesorios.</summary>
        public Transform AccessoryMount => _accessoryMount;

        /// <summary>Objeto visual de accesorio actualmente activo (o null si no hay accesorio).</summary>
        public GameObject ActiveAccessoryObject => _activeAccessoryObject;

        /// <summary>
        /// Configura manualmente los renderers y el punto de montaje (útil para tests o inicialización procedural).
        /// </summary>
        public void ConfigureVisuals(
            Renderer[] paintRenderers,
            Transform accessoryMount = null,
            Renderer[] secondaryPaintRenderers = null)
        {
            _paintRenderers = paintRenderers;
            if (accessoryMount != null)
            {
                _accessoryMount = accessoryMount;
            }

            if (secondaryPaintRenderers != null)
            {
                _secondaryPaintRenderers = secondaryPaintRenderers;
            }
        }

        /// <summary>
        /// Extrae la pintura y el accesorio equipados de <paramref name="loadout"/> y los aplica al autobús.
        /// </summary>
        public void ApplyLoadout(IPlayerCosmeticLoadout loadout)
        {
            if (loadout == null)
            {
                ApplyCosmetics(null, null);
                return;
            }

            loadout.TryGetEquippedItem(CosmeticCategory.BusPaint, out CosmeticItemDefinition paint);
            loadout.TryGetEquippedItem(CosmeticCategory.BusAccessory, out CosmeticItemDefinition accessory);
            ApplyCosmetics(paint, accessory);
        }

        /// <summary>
        /// Aplica directamente las definiciones de pintura y accesorio al autobús.
        /// </summary>
        public void ApplyCosmetics(CosmeticItemDefinition paint, CosmeticItemDefinition accessory)
        {
            ApplyPaint(paint);
            ApplyAccessory(accessory);
        }

        private void ApplyPaint(CosmeticItemDefinition paint)
        {
            if (paint != null)
            {
                AppliedPaintId = paint.Id;
                AppliedPrimaryColor = ToUnityColor(paint.PrimaryColor);
                AppliedSecondaryColor = ToUnityColor(paint.SecondaryColor);
            }
            else
            {
                AppliedPaintId = null;
                AppliedPrimaryColor = Color.white;
                AppliedSecondaryColor = Color.white;
            }

            ApplyColorToRenderers(_paintRenderers, AppliedPrimaryColor);
            ApplyColorToRenderers(_secondaryPaintRenderers, AppliedSecondaryColor);
        }

        private void ApplyAccessory(CosmeticItemDefinition accessory)
        {
            if (accessory != null)
            {
                AppliedAccessoryId = accessory.Id;
                AppliedVisualKey = accessory.VisualKey;
            }
            else
            {
                AppliedAccessoryId = null;
                AppliedVisualKey = null;
            }

            Transform mount = EnsureAccessoryMount();
            DeactivateAllChildren(mount);
            _activeAccessoryObject = null;

            if (accessory == null ||
                string.IsNullOrWhiteSpace(accessory.VisualKey) ||
                string.Equals(accessory.VisualKey, "acc_none", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            GameObject accessoryGo = FindOrCreateAccessoryVisual(mount, accessory);
            if (accessoryGo == null)
            {
                return;
            }

            accessoryGo.SetActive(true);
            Color primaryColor = ToUnityColor(accessory.PrimaryColor);
            Renderer[] renderers = accessoryGo.GetComponentsInChildren<Renderer>(includeInactive: true);
            ApplyColorToRenderers(renderers, primaryColor);
            _activeAccessoryObject = accessoryGo;
        }

        private Transform EnsureAccessoryMount()
        {
            if (_accessoryMount != null)
            {
                return _accessoryMount;
            }

            Transform existing = transform.Find("AccessoryMount");
            if (existing != null)
            {
                _accessoryMount = existing;
                return _accessoryMount;
            }

            var mountGo = new GameObject("AccessoryMount");
            mountGo.transform.SetParent(transform, false);
            _accessoryMount = mountGo.transform;
            return _accessoryMount;
        }

        private static void DeactivateAllChildren(Transform mount)
        {
            if (mount == null)
            {
                return;
            }

            for (int i = 0; i < mount.childCount; i++)
            {
                Transform child = mount.GetChild(i);
                if (child != null)
                {
                    child.gameObject.SetActive(false);
                }
            }
        }

        private static GameObject FindOrCreateAccessoryVisual(Transform mount, CosmeticItemDefinition accessory)
        {
            for (int i = 0; i < mount.childCount; i++)
            {
                Transform child = mount.GetChild(i);
                if (child == null)
                {
                    continue;
                }

                if (string.Equals(child.name, accessory.VisualKey, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(child.name, accessory.Id, StringComparison.OrdinalIgnoreCase))
                {
                    return child.gameObject;
                }
            }

            GameObject primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
            primitive.name = accessory.VisualKey;
            primitive.transform.SetParent(mount, false);

            Collider col = primitive.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying)
                {
                    Destroy(col);
                }
                else
                {
                    DestroyImmediate(col);
                }
            }

            ConfigureAccessoryPlaceholderTransform(primitive.transform, accessory.VisualKey);
            return primitive;
        }

        private static void ConfigureAccessoryPlaceholderTransform(Transform target, string visualKey)
        {
            switch (visualKey)
            {
                case "acc_led_sign":
                    target.localPosition = new Vector3(0f, 2.95f, 4.75f);
                    target.localScale = new Vector3(1.8f, 0.35f, 0.2f);
                    break;
                case "acc_chrome_trim":
                    target.localPosition = new Vector3(0f, 0.7f, 5.05f);
                    target.localScale = new Vector3(2.2f, 0.18f, 0.18f);
                    break;
                case "acc_bike_rack":
                    target.localPosition = new Vector3(0f, 0.8f, 5.25f);
                    target.localScale = new Vector3(1.6f, 0.45f, 0.4f);
                    break;
                default:
                    target.localPosition = new Vector3(0f, 2.5f, 0f);
                    target.localScale = new Vector3(0.8f, 0.35f, 0.8f);
                    break;
            }
        }

        private void ApplyColorToRenderers(Renderer[] renderers, Color color)
        {
            if (renderers == null || renderers.Length == 0)
            {
                return;
            }

            if (_propertyBlock == null)
            {
                _propertyBlock = new MaterialPropertyBlock();
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_propertyBlock);
                _propertyBlock.SetColor(BaseColorShaderId, color);
                _propertyBlock.SetColor(ColorShaderId, color);
                r.SetPropertyBlock(_propertyBlock);
            }
        }

        private static Color ToUnityColor(CosmeticColorRgba rgba)
        {
            return new Color(rgba.R, rgba.G, rgba.B, rgba.A);
        }
    }
}
