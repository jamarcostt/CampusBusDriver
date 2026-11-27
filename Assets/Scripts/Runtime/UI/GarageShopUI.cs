using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using CampusBusDriver.Core.Economy;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Controlador de interfaz para la tienda/garaje de mejoras y cosméticos (ECO-04..ECO-12).
    /// Se enlaza a <see cref="IEconomyProfile"/> y expone acciones desacopladas listas para el futuro menú 3D (Slice 12).
    /// </summary>
    [DisallowMultipleComponent]
    public class GarageShopUI : MonoBehaviour
    {
        [Header("Theme")]
        [SerializeField] private CampusUiThemeAsset _theme;

        [Header("Optional UI Elements")]
        [Tooltip("Texto opcional que muestra el saldo disponible del monedero.")]
        [SerializeField] private TMP_Text _balanceText;

        [Tooltip("Texto opcional que muestra el estado o resultado de la última operación.")]
        [SerializeField] private TMP_Text _statusFeedbackText;

        private IEconomyProfile _profile;

        /// <summary>Tema visual resuelto para la tienda del garaje.</summary>
        public CampusUiThemeAsset Theme => CampusUiThemeAsset.Resolve(_theme);

        /// <summary>Perfil económico actualmente enlazado.</summary>
        public IEconomyProfile Profile => _profile;

        /// <summary>Indica si existe un perfil económico enlazado.</summary>
        public bool IsBound => _profile != null;

        /// <summary>Texto opcional del saldo.</summary>
        public TMP_Text BalanceText => _balanceText;

        /// <summary>Texto opcional de feedback de estado.</summary>
        public TMP_Text StatusFeedbackText => _statusFeedbackText;

        /// <summary>Último mensaje de feedback generado por una acción de tienda.</summary>
        public string LastFeedbackMessage { get; private set; } = string.Empty;

        /// <summary>Evento emitido al enlazar el perfil o al actualizarse el estado de la tienda.</summary>
        public event Action OnStoreUpdated;

        private void Awake()
        {
            _theme = CampusUiThemeAsset.Resolve(_theme);
        }

        private void OnDestroy()
        {
            UnbindProfile();
        }

        /// <summary>
        /// Configura manualmente los textos opcionales de la tienda (útil para tests o UI procedural).
        /// </summary>
        public void SetTexts(TMP_Text balanceText, TMP_Text statusFeedbackText = null)
        {
            _balanceText = balanceText;
            _statusFeedbackText = statusFeedbackText;
            RefreshBalanceDisplay();
        }

        /// <summary>
        /// Enlaza un perfil económico reactivo a la tienda y sincroniza los textos de estado.
        /// </summary>
        public void Bind(IEconomyProfile profile)
        {
            UnbindProfile();

            _profile = profile;
            if (_profile != null)
            {
                _profile.ProfileChanged += HandleProfileChanged;
            }

            RefreshBalanceDisplay();
            if (_profile != null)
            {
                OnStoreUpdated?.Invoke();
            }
        }

        /// <summary>
        /// Intenta comprar el siguiente nivel de la mejora especificada en el perfil enlazado.
        /// </summary>
        public UpgradePurchaseResult PurchaseUpgrade(UpgradeCategory category)
        {
            if (_profile == null)
            {
                SetFeedback("Tienda no enlazada a ningún perfil económico.");
                return new UpgradePurchaseResult(
                    UpgradePurchaseOutcome.UpgradeNotFound,
                    category,
                    0,
                    0,
                    0.0,
                    0.0);
            }

            UpgradePurchaseResult result = _profile.PurchaseUpgrade(category);
            string displayName = _profile.Upgrades.Catalog.TryGetByCategory(category, out UpgradeDefinition def)
                ? def.DisplayName
                : category.ToString();

            switch (result.Outcome)
            {
                case UpgradePurchaseOutcome.Success:
                    SetFeedback(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} mejorado a nivel {1} (-{2:F2} €).",
                        displayName,
                        result.NewLevel,
                        result.CostPaid));
                    break;
                case UpgradePurchaseOutcome.AlreadyAtMaxLevel:
                    SetFeedback(string.Format(
                        CultureInfo.InvariantCulture,
                        "{0} ya está en el nivel máximo ({1}).",
                        displayName,
                        result.NewLevel));
                    break;
                case UpgradePurchaseOutcome.InsufficientFunds:
                    SetFeedback(string.Format(
                        CultureInfo.InvariantCulture,
                        "Saldo insuficiente para mejorar {0}.",
                        displayName));
                    break;
                default:
                    SetFeedback($"Mejora no disponible: {displayName}.");
                    break;
            }

            RefreshBalanceDisplay();
            return result;
        }

        /// <summary>
        /// Compra y equipa un cosmético si aún no está desbloqueado, o lo equipa directamente si ya es propiedad del jugador.
        /// </summary>
        public bool PurchaseOrEquipCosmetic(string itemId)
        {
            if (_profile == null)
            {
                SetFeedback("Tienda no enlazada a ningún perfil económico.");
                return false;
            }

            if (string.IsNullOrWhiteSpace(itemId))
            {
                SetFeedback("Identificador de cosmético no válido.");
                return false;
            }

            string displayName = _profile.Cosmetics.Catalog.TryGetById(itemId, out CosmeticItemDefinition def)
                ? def.DisplayName
                : itemId;

            if (_profile.Cosmetics.IsOwned(itemId))
            {
                bool equipped = _profile.EquipCosmetic(itemId);
                SetFeedback(equipped
                    ? $"Cosmético equipado: {displayName}."
                    : $"No se pudo equipar el cosmético: {displayName}.");
                RefreshBalanceDisplay();
                return equipped;
            }

            CosmeticPurchaseResult result = _profile.PurchaseCosmetic(itemId, equipOnPurchase: true);
            switch (result.Outcome)
            {
                case CosmeticPurchaseOutcome.Success:
                    SetFeedback(string.Format(
                        CultureInfo.InvariantCulture,
                        "Cosmético comprado y equipado: {0} (-{1:F2} €).",
                        displayName,
                        result.CostPaid));
                    break;
                case CosmeticPurchaseOutcome.InsufficientFunds:
                    SetFeedback($"Saldo insuficiente para comprar {displayName}.");
                    break;
                case CosmeticPurchaseOutcome.ItemNotFound:
                    SetFeedback($"Cosmético no encontrado: {itemId}.");
                    break;
                default:
                    SetFeedback($"No se pudo completar la operación para {displayName}.");
                    break;
            }

            RefreshBalanceDisplay();
            return result.Succeeded;
        }

        private void UnbindProfile()
        {
            if (_profile != null)
            {
                _profile.ProfileChanged -= HandleProfileChanged;
                _profile = null;
            }
        }

        private void HandleProfileChanged(EconomyProfileSnapshot _)
        {
            RefreshBalanceDisplay();
            OnStoreUpdated?.Invoke();
        }

        private void RefreshBalanceDisplay()
        {
            string value = (_profile == null || _profile.Wallet == null)
                ? string.Empty
                : string.Format(CultureInfo.InvariantCulture, "Saldo: {0:F2} €", _profile.Wallet.Balance);

            if (_balanceText != null)
            {
                _balanceText.text = value;
            }
        }

        private void SetFeedback(string message)
        {
            LastFeedbackMessage = message ?? string.Empty;
            if (_statusFeedbackText != null)
            {
                _statusFeedbackText.text = LastFeedbackMessage;
            }
        }
    }
}
