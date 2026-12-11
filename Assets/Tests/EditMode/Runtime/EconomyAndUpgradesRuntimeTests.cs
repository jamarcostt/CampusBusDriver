using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using CampusBusDriver.Core.Economy;
using CampusBusDriver.Core.Incidents;
using CampusBusDriver.Core.Passengers;
using CampusBusDriver.Core.Reputation;
using CampusBusDriver.Core.Tuning;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Session;
using CampusBusDriver.Runtime.Tuning;
using CampusBusDriver.Runtime.UI;

namespace CampusBusDriver.Tests.EditMode.Runtime
{
    /// <summary>
    /// Pruebas de integración en EditMode para el sistema económico, mejoras del autobús y cosméticos (ECO-01..ECO-12).
    /// </summary>
    [TestFixture]
    public sealed class EconomyAndUpgradesRuntimeTests
    {
        private const double Tolerance = 1e-6;
        private const float FloatTolerance = 1e-4f;

        private static readonly int BaseColorShaderId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorShaderId = Shader.PropertyToID("_Color");

        private List<Object> _createdObjects;

        [SetUp]
        public void SetUp()
        {
            _createdObjects = new List<Object>();
        }

        [TearDown]
        public void TearDown()
        {
            Time.timeScale = 1f;

            for (int i = _createdObjects.Count - 1; i >= 0; i--)
            {
                if (_createdObjects[i] != null)
                {
                    Object.DestroyImmediate(_createdObjects[i]);
                }
            }

            _createdObjects.Clear();
        }

        private TMP_Text CreateTmpTextObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            _createdObjects.Add(go);
            return go.GetComponent<TextMeshProUGUI>();
        }

        private Button CreateButtonObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            _createdObjects.Add(go);
            return go.GetComponent<Button>();
        }

        private GameObject CreatePanelObject(string name)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            _createdObjects.Add(go);
            return go;
        }

        private (ShiftSessionController session, BusController bus, BusDoorController door, BusOccupancyDynamics occupancy) CreateSimulationRig(
            EconomyProfile economyProfile = null,
            int seed = 42,
            string dailyEventId = "NONE",
            bool initializeNow = true)
        {
            var busGo = new GameObject("TestBus", typeof(BoxCollider), typeof(Rigidbody));
            _createdObjects.Add(busGo);

            var bus = busGo.AddComponent<BusController>();
            var door = busGo.AddComponent<BusDoorController>();
            door.DoorTransitionDuration = 0f;
            var occupancy = busGo.AddComponent<BusOccupancyDynamics>();

            var sessionGo = new GameObject("TestSession");
            _createdObjects.Add(sessionGo);
            var session = sessionGo.AddComponent<ShiftSessionController>();
            session.SetBusController(bus);
            session.SetDoorController(door);
            session.SetOccupancyDynamics(occupancy);

            if (initializeNow)
            {
                session.Initialize(seed: seed, dailyEventId: dailyEventId, economyProfile: economyProfile);
            }

            return (session, bus, door, occupancy);
        }

        private static void AssertColorMatchesRgba(Color actual, CosmeticColorRgba expected)
        {
            Assert.That(actual.r, Is.EqualTo(expected.R).Within(FloatTolerance));
            Assert.That(actual.g, Is.EqualTo(expected.G).Within(FloatTolerance));
            Assert.That(actual.b, Is.EqualTo(expected.B).Within(FloatTolerance));
            Assert.That(actual.a, Is.EqualTo(expected.A).Within(FloatTolerance));
        }

        [Test]
        public void TuningProfile_ToGameplayTuning_MapsEconomyParameters()
        {
            var profile = ScriptableObject.CreateInstance<TuningProfile>();
            _createdObjects.Add(profile);

            // 1. Verificar valores por defecto
            GameplayTuning defaultTuning = profile.ToGameplayTuning();
            Assert.That(defaultTuning.Economy.InitialBalance, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(defaultTuning.Economy.HourlyBasePay, Is.EqualTo(25.0).Within(Tolerance));
            Assert.That(defaultTuning.Economy.MinReputationPayMultiplier, Is.EqualTo(0.5).Within(Tolerance));
            Assert.That(defaultTuning.Economy.MaxReputationPayMultiplier, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(defaultTuning.Economy.BonusPerExtraPassenger, Is.EqualTo(2.0).Within(Tolerance));
            Assert.That(defaultTuning.Economy.MaxUpgradeLevel, Is.EqualTo(5));
            Assert.That(defaultTuning.Economy.LevelOneUpgradeCost, Is.EqualTo(200.0).Within(Tolerance));
            Assert.That(defaultTuning.Economy.UpgradeCostGrowthFactor, Is.EqualTo(1.7).Within(Tolerance));
            Assert.That(defaultTuning.Economy.MaxLoadHandlingPenalty, Is.EqualTo(0.25).Within(Tolerance));
            Assert.That(defaultTuning.Economy.HandlingLoadPenaltyReductionPerLevel, Is.EqualTo(0.20).Within(Tolerance));
            Assert.That(defaultTuning.Economy.MaxLoadSpeedPenalty, Is.EqualTo(0.20).Within(Tolerance));
            Assert.That(defaultTuning.Economy.SpeedLoadPenaltyReductionPerLevel, Is.EqualTo(0.20).Within(Tolerance));
            Assert.That(defaultTuning.Economy.AccelerationBonusPerLevel, Is.EqualTo(0.08).Within(Tolerance));
            Assert.That(defaultTuning.Economy.DoorDurationReductionPerLevel, Is.EqualTo(0.10).Within(Tolerance));
            Assert.That(defaultTuning.Economy.MinDoorDurationMultiplier, Is.EqualTo(0.40).Within(Tolerance));

            // 2. Modificar todos los campos serializados de economía y comprobar proyección exacta
            var serialized = new SerializedObject(profile);
            serialized.FindProperty("_initialBalance").doubleValue = 120.0;
            serialized.FindProperty("_hourlyBasePay").doubleValue = 40.0;
            serialized.FindProperty("_minReputationPayMultiplier").doubleValue = 0.6;
            serialized.FindProperty("_maxReputationPayMultiplier").doubleValue = 1.8;
            serialized.FindProperty("_bonusPerExtraPassenger").doubleValue = 3.5;
            serialized.FindProperty("_maxUpgradeLevel").intValue = 6;
            serialized.FindProperty("_levelOneUpgradeCost").doubleValue = 150.0;
            serialized.FindProperty("_upgradeCostGrowthFactor").doubleValue = 1.5;
            serialized.FindProperty("_maxLoadHandlingPenalty").doubleValue = 0.30;
            serialized.FindProperty("_handlingLoadPenaltyReductionPerLevel").doubleValue = 0.15;
            serialized.FindProperty("_maxLoadSpeedPenalty").doubleValue = 0.28;
            serialized.FindProperty("_speedLoadPenaltyReductionPerLevel").doubleValue = 0.16;
            serialized.FindProperty("_accelerationBonusPerLevel").doubleValue = 0.12;
            serialized.FindProperty("_doorDurationReductionPerLevel").doubleValue = 0.08;
            serialized.FindProperty("_minDoorDurationMultiplier").doubleValue = 0.35;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GameplayTuning customTuning = TuningProfile.ResolveTuning(profile);
            EconomyTuning economy = customTuning.Economy;

            Assert.That(economy.InitialBalance, Is.EqualTo(120.0).Within(Tolerance));
            Assert.That(economy.HourlyBasePay, Is.EqualTo(40.0).Within(Tolerance));
            Assert.That(economy.MinReputationPayMultiplier, Is.EqualTo(0.6).Within(Tolerance));
            Assert.That(economy.MaxReputationPayMultiplier, Is.EqualTo(1.8).Within(Tolerance));
            Assert.That(economy.BonusPerExtraPassenger, Is.EqualTo(3.5).Within(Tolerance));
            Assert.That(economy.MaxUpgradeLevel, Is.EqualTo(6));
            Assert.That(economy.LevelOneUpgradeCost, Is.EqualTo(150.0).Within(Tolerance));
            Assert.That(economy.UpgradeCostGrowthFactor, Is.EqualTo(1.5).Within(Tolerance));
            Assert.That(economy.MaxLoadHandlingPenalty, Is.EqualTo(0.30).Within(Tolerance));
            Assert.That(economy.HandlingLoadPenaltyReductionPerLevel, Is.EqualTo(0.15).Within(Tolerance));
            Assert.That(economy.MaxLoadSpeedPenalty, Is.EqualTo(0.28).Within(Tolerance));
            Assert.That(economy.SpeedLoadPenaltyReductionPerLevel, Is.EqualTo(0.16).Within(Tolerance));
            Assert.That(economy.AccelerationBonusPerLevel, Is.EqualTo(0.12).Within(Tolerance));
            Assert.That(economy.DoorDurationReductionPerLevel, Is.EqualTo(0.08).Within(Tolerance));
            Assert.That(economy.MinDoorDurationMultiplier, Is.EqualTo(0.35).Within(Tolerance));
        }

        [Test]
        public void ShiftSessionController_WithEconomyUpgrades_ProjectsModifiersOntoBusAndSubsystems()
        {
            var economyProfile = new EconomyProfile(GameplayTuning.Default);
            economyProfile.Upgrades.RestoreLevels(new Dictionary<UpgradeCategory, int>
            {
                { UpgradeCategory.Handling, 3 },
                { UpgradeCategory.Speed, 2 },
                { UpgradeCategory.Acceleration, 4 },
                { UpgradeCategory.Doors, 3 },
                { UpgradeCategory.Comfort, 2 },
                { UpgradeCategory.Horn, 4 }
            });

            var (session, bus, _, occupancy) = CreateSimulationRig(economyProfile: economyProfile);

            AppliedUpgradeModifiers modifiers = session.ActiveUpgradeModifiers;
            Assert.That(modifiers.HandlingLevel, Is.EqualTo(3));
            Assert.That(modifiers.SpeedLevel, Is.EqualTo(2));
            Assert.That(modifiers.AccelerationLevel, Is.EqualTo(4));
            Assert.That(modifiers.DoorsLevel, Is.EqualTo(3));
            Assert.That(modifiers.ComfortLevel, Is.EqualTo(2));
            Assert.That(modifiers.HornLevel, Is.EqualTo(4));

            Assert.That(session.HandlingUpgradeLevel, Is.EqualTo(3));
            Assert.That(session.SpeedUpgradeLevel, Is.EqualTo(2));
            Assert.That(session.AccelerationUpgradeLevel, Is.EqualTo(4));
            Assert.That(session.DoorsUpgradeLevel, Is.EqualTo(3));
            Assert.That(session.ComfortUpgradeLevel, Is.EqualTo(2));
            Assert.That(session.HornUpgradeLevel, Is.EqualTo(4));

            Assert.That(session.Stress.ComfortLevel, Is.EqualTo(2));
            Assert.That(session.Horn.HornLevel, Is.EqualTo(4));
            Assert.That(session.Horn.CooldownDurationSeconds, Is.EqualTo(18.0).Within(Tolerance));

            // Sin pasajeros (carga 0): aceleración (1 + 4 * 0.08 = 1.32) y velocidad punta N2 (114 / 110).
            float expectedBaseSpeedMult = 114f / 110f;
            Assert.That(bus.AccelerationMultiplier, Is.EqualTo(1.32f).Within(FloatTolerance));
            Assert.That(bus.SteeringMultiplier, Is.EqualTo(1.0f).Within(FloatTolerance));
            Assert.That(bus.TopSpeedMultiplier, Is.EqualTo(expectedBaseSpeedMult).Within(FloatTolerance));
            Assert.That(bus.EffectiveMotorTorque, Is.EqualTo(bus.MotorTorque * 1.32f).Within(1e-2f));
            Assert.That(bus.EffectiveMaxSpeedKmh, Is.EqualTo(bus.MaxSpeedKmh * expectedBaseSpeedMult).Within(1e-2f));
            Assert.That(bus.EffectiveMaxSteerAngle, Is.EqualTo(bus.MaxSteerAngle).Within(FloatTolerance));

            // A plena carga (40/40 pasajeros, loadRatio = 1.0):
            // Handling N3 => penalización 0.25 * (1 - 3 * 0.20) = 0.10 => multiplicador 0.90.
            // Speed N2    => base 114/110 y penalización 0.20 * (1 - 2 * 0.20) = 0.12 => multiplicador (114/110) * 0.88.
            occupancy.SetPassengerCount(occupancy.MaxCapacity);

            float expectedLoadedSpeedMult = expectedBaseSpeedMult * 0.88f;
            Assert.That(occupancy.HasUpgradeModifiers, Is.True);
            Assert.That(bus.SteeringMultiplier, Is.EqualTo(0.90f).Within(FloatTolerance));
            Assert.That(bus.TopSpeedMultiplier, Is.EqualTo(expectedLoadedSpeedMult).Within(FloatTolerance));
            Assert.That(bus.EffectiveMaxSteerAngle, Is.EqualTo(bus.MaxSteerAngle * 0.90f).Within(FloatTolerance));
            Assert.That(bus.EffectiveMaxSpeedKmh, Is.EqualTo(bus.MaxSpeedKmh * expectedLoadedSpeedMult).Within(1e-2f));
            Assert.That(bus.EffectiveMotorTorque, Is.EqualTo(bus.MotorTorque * 1.32f).Within(1e-2f));
        }

        [Test]
        public void ShiftSessionController_ShiftCompletionAndAbandonment_UpdateWalletAndEmitEarnings()
        {
            // 1. Finalización normal de la jornada: calcula ingresos, emite evento y acredita saldo.
            var completionProfile = new EconomyProfile(GameplayTuning.Default);
            completionProfile.Wallet.RestoreState(50.0);

            var (completionSession, _, _, _) = CreateSimulationRig(economyProfile: completionProfile, seed: 42, dailyEventId: "NONE");
            ShiftEarningsResult emittedCompletion = default;
            int completionEmitCount = 0;
            completionSession.OnShiftEarningsCalculated += res =>
            {
                emittedCompletion = res;
                completionEmitCount++;
            };

            completionSession.StartShift();
            CompleteShift(completionSession);

            Assert.That(completionSession.IsShiftFinished, Is.True);
            Assert.That(completionSession.HasEarningsResult, Is.True);
            Assert.That(completionEmitCount, Is.EqualTo(1));
            Assert.That(completionSession.LastEarningsResult.IsAbandoned, Is.False);
            Assert.That(completionSession.LastEarningsResult.TotalEarnings, Is.GreaterThan(0.0));
            Assert.That(emittedCompletion.TotalEarnings, Is.EqualTo(completionSession.LastEarningsResult.TotalEarnings).Within(Tolerance));
            Assert.That(
                completionProfile.Wallet.Balance,
                Is.EqualTo(50.0 + completionSession.LastEarningsResult.TotalEarnings).Within(Tolerance));

            // 2. Abandono voluntario: ingresos a 0 € y el saldo no se incrementa.
            var abandonProfile = new EconomyProfile(GameplayTuning.Default);
            abandonProfile.Wallet.RestoreState(100.0);

            var (abandonSession, _, _, _) = CreateSimulationRig(economyProfile: abandonProfile, seed: 42, dailyEventId: "NONE");
            ShiftEarningsResult emittedAbandon = default;
            int abandonEmitCount = 0;
            abandonSession.OnShiftEarningsCalculated += res =>
            {
                emittedAbandon = res;
                abandonEmitCount++;
            };

            abandonSession.StartShift();
            abandonSession.AbandonShift();

            Assert.That(abandonSession.HasEarningsResult, Is.True);
            Assert.That(abandonEmitCount, Is.EqualTo(1));
            Assert.That(abandonSession.LastEarningsResult.IsAbandoned, Is.True);
            Assert.That(abandonSession.LastEarningsResult.TotalEarnings, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(emittedAbandon.TotalEarnings, Is.EqualTo(0.0).Within(Tolerance));
            Assert.That(abandonProfile.Wallet.Balance, Is.EqualTo(100.0).Within(Tolerance));
        }

        [Test]
        public void BusCosmeticsVisualizer_AppliesDefaultAndPurchasedCosmeticsReactively()
        {
            var economyProfile = new EconomyProfile(GameplayTuning.Default);
            economyProfile.Wallet.RestoreState(1000.0);

            var (session, bus, _, _) = CreateSimulationRig(initializeNow: false);
            var visualizer = bus.gameObject.AddComponent<BusCosmeticsVisualizer>();

            GameObject bodyMeshGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bodyMeshGo.name = "BodyMesh";
            bodyMeshGo.transform.SetParent(bus.transform, false);
            var bodyRenderer = bodyMeshGo.GetComponent<MeshRenderer>();

            visualizer.ConfigureVisuals(new Renderer[] { bodyRenderer });
            session.SetCosmeticsVisualizer(visualizer);
            session.Initialize(seed: 42, dailyEventId: "NONE", economyProfile: economyProfile);

            // Cosméticos por defecto aplicados en Initialize
            CosmeticItemDefinition defaultPaint = economyProfile.Cosmetics.Catalog.GetById("PAINT_CAMPUS_GREEN");
            Assert.That(visualizer.AppliedPaintId, Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(visualizer.AppliedAccessoryId, Is.EqualTo("ACC_NONE"));
            Assert.That(visualizer.ActiveAccessoryObject, Is.Null);
            AssertColorMatchesRgba(visualizer.AppliedPrimaryColor, defaultPaint.PrimaryColor);
            AssertColorMatchesRgba(visualizer.AppliedSecondaryColor, defaultPaint.SecondaryColor);

            var propertyBlock = new MaterialPropertyBlock();
            bodyRenderer.GetPropertyBlock(propertyBlock);
            AssertColorMatchesRgba(propertyBlock.GetColor(BaseColorShaderId), defaultPaint.PrimaryColor);
            AssertColorMatchesRgba(propertyBlock.GetColor(ColorShaderId), defaultPaint.PrimaryColor);

            // Compra y equipamiento reactivo de nueva pintura
            CosmeticPurchaseResult paintPurchase = economyProfile.PurchaseCosmetic("PAINT_CANOVAS_BLUE", equipOnPurchase: true);
            Assert.That(paintPurchase.Succeeded, Is.True);

            CosmeticItemDefinition bluePaint = economyProfile.Cosmetics.Catalog.GetById("PAINT_CANOVAS_BLUE");
            Assert.That(visualizer.AppliedPaintId, Is.EqualTo("PAINT_CANOVAS_BLUE"));
            Assert.That(session.EquippedPaintId, Is.EqualTo("PAINT_CANOVAS_BLUE"));
            AssertColorMatchesRgba(visualizer.AppliedPrimaryColor, bluePaint.PrimaryColor);
            AssertColorMatchesRgba(visualizer.AppliedSecondaryColor, bluePaint.SecondaryColor);

            bodyRenderer.GetPropertyBlock(propertyBlock);
            AssertColorMatchesRgba(propertyBlock.GetColor(BaseColorShaderId), bluePaint.PrimaryColor);
            AssertColorMatchesRgba(propertyBlock.GetColor(ColorShaderId), bluePaint.PrimaryColor);

            // Compra y equipamiento reactivo de nuevo accesorio en AccessoryMount
            CosmeticPurchaseResult accPurchase = economyProfile.PurchaseCosmetic("ACC_LED_SIGN", equipOnPurchase: true);
            Assert.That(accPurchase.Succeeded, Is.True);

            Assert.That(visualizer.AppliedAccessoryId, Is.EqualTo("ACC_LED_SIGN"));
            Assert.That(visualizer.AppliedVisualKey, Is.EqualTo("acc_led_sign"));
            Assert.That(session.EquippedAccessoryId, Is.EqualTo("ACC_LED_SIGN"));
            Assert.That(visualizer.AccessoryMount, Is.Not.Null);
            Assert.That(visualizer.ActiveAccessoryObject, Is.Not.Null);
            Assert.That(visualizer.ActiveAccessoryObject.activeSelf, Is.True);
            Assert.That(visualizer.ActiveAccessoryObject.transform.parent, Is.EqualTo(visualizer.AccessoryMount));
            Assert.That(visualizer.AccessoryMount.childCount, Is.GreaterThanOrEqualTo(1));
        }

        [Test]
        public void ShiftSummaryUI_WithEarningsResult_DisplaysEarningsTextAndFallback()
        {
            var economyProfile = new EconomyProfile(GameplayTuning.Default);
            economyProfile.Wallet.RestoreState(25.0);

            var (session, _, _, _) = CreateSimulationRig(economyProfile: economyProfile, seed: 42, dailyEventId: "NONE");
            session.StartShift();
            CompleteShift(session);
            Assert.That(session.HasEarningsResult, Is.True);

            var summaryGo = new GameObject("ShiftSummaryUI");
            _createdObjects.Add(summaryGo);
            var summaryUI = summaryGo.AddComponent<ShiftSummaryUI>();

            var panel = CreatePanelObject("SummaryPanel");
            var titleText = CreateTmpTextObject("TitleText");
            var passengersText = CreateTmpTextObject("PassengersText");
            var incidentsText = CreateTmpTextObject("IncidentsText");
            var reputationText = CreateTmpTextObject("ReputationText");
            var earningsText = CreateTmpTextObject("EarningsText");
            var continueBtn = CreateButtonObject("ContinueBtn");

            summaryUI.SetReferences(
                session,
                panel,
                titleText,
                passengersText,
                incidentsText,
                reputationText,
                continueBtn);
            summaryUI.SetEarningsText(earningsText);

            ShiftPassengerSummary passSummary = session.Passengers.GetSummary();
            IncidentTally tally = session.Incidents.Tally;
            ReputationEvaluation eval = session.FinalEvaluation;
            ShiftEarningsResult earnings = session.LastEarningsResult;

            string expectedTotalStr = earnings.TotalEarnings.ToString("F2", CultureInfo.InvariantCulture);
            string expectedBalanceStr = economyProfile.Wallet.Balance.ToString("F2", CultureInfo.InvariantCulture);

            // 1. Con _earningsText enlazado: muestra desglose económico y no altera _reputationText
            summaryUI.ShowSummary(eval, passSummary, tally, abandoned: false);

            Assert.That(summaryUI.IsVisible, Is.True);
            Assert.That(earningsText.text, Does.Contain("Ingresos totales:"));
            Assert.That(earningsText.text, Does.Contain(expectedTotalStr));
            Assert.That(earningsText.text, Does.Contain("Base:"));
            Assert.That(earningsText.text, Does.Contain("Bonus pasajeros"));
            Assert.That(earningsText.text, Does.Contain("Saldo en monedero:"));
            Assert.That(earningsText.text, Does.Contain(expectedBalanceStr));
            Assert.That(reputationText.text, Does.Contain("Reputación final:"));
            Assert.That(reputationText.text, Does.Not.Contain("Ingresos:"));

            // 2. Fallback con _earningsText == null: adjunta línea de ingresos sin romper _reputationText
            summaryUI.SetEarningsText(null);
            summaryUI.ShowSummary(eval, passSummary, tally, abandoned: false);

            Assert.That(reputationText.text, Does.Contain("Reputación inicial:"));
            Assert.That(reputationText.text, Does.Contain("Reputación final:"));
            Assert.That(reputationText.text, Does.Contain($"Ingresos: {expectedTotalStr} €"));
            Assert.That(reputationText.text, Does.Contain($"Saldo: {expectedBalanceStr} €"));
        }

        [Test]
        public void GarageShopUI_BindPurchaseUpgradeAndCosmetic_UpdatesWalletTextsAndEvents()
        {
            var shopGo = new GameObject("GarageShopUI");
            _createdObjects.Add(shopGo);
            var shopUI = shopGo.AddComponent<GarageShopUI>();

            var balanceText = CreateTmpTextObject("BalanceText");
            var feedbackText = CreateTmpTextObject("FeedbackText");
            shopUI.SetTexts(balanceText, feedbackText);

            var profile = new EconomyProfile(GameplayTuning.Default);
            profile.Wallet.RestoreState(400.0);

            int storeUpdatedCount = 0;
            shopUI.OnStoreUpdated += () => storeUpdatedCount++;

            // 1. Enlazar perfil
            shopUI.Bind(profile);

            Assert.That(shopUI.IsBound, Is.True);
            Assert.That(shopUI.Profile, Is.SameAs(profile));
            Assert.That(storeUpdatedCount, Is.EqualTo(1));
            Assert.That(balanceText.text, Is.EqualTo("Saldo: 400.00 €"));

            // 2. Compra exitosa de mejora nivel 1 (200.00 €) -> quedan 200.00 €
            UpgradePurchaseResult firstUpgrade = shopUI.PurchaseUpgrade(UpgradeCategory.Acceleration);

            Assert.That(firstUpgrade.Succeeded, Is.True);
            Assert.That(firstUpgrade.Outcome, Is.EqualTo(UpgradePurchaseOutcome.Success));
            Assert.That(firstUpgrade.NewLevel, Is.EqualTo(1));
            Assert.That(firstUpgrade.CostPaid, Is.EqualTo(200.0).Within(Tolerance));
            Assert.That(storeUpdatedCount, Is.EqualTo(2));
            Assert.That(balanceText.text, Is.EqualTo("Saldo: 200.00 €"));
            Assert.That(feedbackText.text, Does.Contain("nivel 1"));
            Assert.That(feedbackText.text, Does.Contain("200.00 €"));

            // 3. Fallo por saldo insuficiente al intentar nivel 2 (340.00 € > 200.00 €)
            UpgradePurchaseResult failedUpgrade = shopUI.PurchaseUpgrade(UpgradeCategory.Acceleration);

            Assert.That(failedUpgrade.Succeeded, Is.False);
            Assert.That(failedUpgrade.Outcome, Is.EqualTo(UpgradePurchaseOutcome.InsufficientFunds));
            Assert.That(failedUpgrade.NewLevel, Is.EqualTo(1));
            Assert.That(storeUpdatedCount, Is.EqualTo(2));
            Assert.That(balanceText.text, Is.EqualTo("Saldo: 200.00 €"));
            Assert.That(feedbackText.text, Does.Contain("Saldo insuficiente"));
            Assert.That(shopUI.LastFeedbackMessage, Is.EqualTo(feedbackText.text));

            // 4. Compra y equipamiento de cosmético ("PAINT_CANOVAS_BLUE", 150.00 €) -> quedan 50.00 €
            bool boughtPaint = shopUI.PurchaseOrEquipCosmetic("PAINT_CANOVAS_BLUE");

            Assert.That(boughtPaint, Is.True);
            Assert.That(profile.Cosmetics.IsOwned("PAINT_CANOVAS_BLUE"), Is.True);
            Assert.That(profile.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CANOVAS_BLUE"));
            Assert.That(storeUpdatedCount, Is.EqualTo(3));
            Assert.That(balanceText.text, Is.EqualTo("Saldo: 50.00 €"));
            Assert.That(feedbackText.text, Does.Contain("Cosmético comprado y equipado"));

            // 5. Reequipar cosmético ya poseído ("PAINT_CAMPUS_GREEN") sin coste adicional
            bool equippedOwned = shopUI.PurchaseOrEquipCosmetic("PAINT_CAMPUS_GREEN");

            Assert.That(equippedOwned, Is.True);
            Assert.That(profile.Cosmetics.GetEquippedId(CosmeticCategory.BusPaint), Is.EqualTo("PAINT_CAMPUS_GREEN"));
            Assert.That(storeUpdatedCount, Is.EqualTo(4));
            Assert.That(balanceText.text, Is.EqualTo("Saldo: 50.00 €"));
            Assert.That(feedbackText.text, Does.Contain("Cosmético equipado"));
        }

        private static void CompleteShift(ShiftSessionController session)
        {
            double fullShiftRealSeconds = (session.Clock.Schedule.DurationGameMinutes / session.GameplayTuning.Shift.GameMinutesPerRealSecond) + 20.0;
            session.Clock.Advance(fullShiftRealSeconds);
        }
    }
}
