using System;
using CampusBusDriver.Core.Tuning;

namespace CampusBusDriver.Core.Economy
{
    /// <summary>
    /// Contrato del agregado raíz de progresión económica (monedero, ingresos, mejoras y cosméticos).
    /// </summary>
    public interface IEconomyProfile
    {
        /// <summary>Monedero del jugador.</summary>
        IEconomyWallet Wallet { get; }

        /// <summary>Estado de mejoras mecánicas y de cabina.</summary>
        IPlayerUpgradeState Upgrades { get; }

        /// <summary>Inventario y equipamiento cosmético del autobús.</summary>
        IPlayerCosmeticLoadout Cosmetics { get; }

        /// <summary>Calculador de ingresos por jornada.</summary>
        IShiftEarningsCalculator EarningsCalculator { get; }

        /// <summary>Configuración de gameplay asociada al perfil.</summary>
        GameplayTuning Tuning { get; }

        /// <summary>Instantánea unificada actual del perfil económico.</summary>
        EconomyProfileSnapshot Snapshot { get; }

        /// <summary>Evento emitido cuando cambia el saldo, las mejoras o los cosméticos.</summary>
        event Action<EconomyProfileSnapshot> ProfileChanged;

        /// <summary>Calcula los ingresos de la jornada y, si no fue abandonada, los abona en el monedero.</summary>
        ShiftEarningsResult ApplyShiftEarnings(ShiftEarningsInputs inputs);

        /// <summary>Intenta comprar el siguiente nivel de la mejora indicada usando el monedero del perfil.</summary>
        UpgradePurchaseResult PurchaseUpgrade(UpgradeCategory category);

        /// <summary>Intenta comprar un cosmético usando el monedero del perfil.</summary>
        CosmeticPurchaseResult PurchaseCosmetic(string itemId, bool equipOnPurchase = false);

        /// <summary>Equipa un cosmético ya desbloqueado.</summary>
        bool EquipCosmetic(string itemId);

        /// <summary>Obtiene los modificadores efectivos actuales de las mejoras compradas.</summary>
        AppliedUpgradeModifiers GetAppliedModifiers();
    }
}
