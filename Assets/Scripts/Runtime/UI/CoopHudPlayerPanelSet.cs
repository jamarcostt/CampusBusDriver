using System;
using System.Globalization;
using CampusBusDriver.Core.Coop;
using CampusBusDriver.Core.Horn;
using CampusBusDriver.Core.Stress;
using CampusBusDriver.Runtime.Bus;
using CampusBusDriver.Runtime.Input;
using CampusBusDriver.Runtime.Session;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Conjunto de paneles de HUD asociados a un jugador cooperativo (P1 o P2).
    /// Encapsula la resolucion por nombre de sus componentes y el refresco con dirty-checking.
    /// </summary>
    public sealed class CoopHudPlayerPanelSet
    {
        private static readonly CultureInfo InvariantCulture = CultureInfo.InvariantCulture;

        private readonly CampusUiThemeAsset _theme;
        private readonly Sprite _doorsClosedSprite;
        private readonly Sprite _doorsOpenSprite;
        private readonly Sprite _faceHappySprite;
        private readonly Sprite _faceNeutralSprite;
        private readonly Sprite _faceStressedSprite;
        private readonly float _alertBlinkSpeed;
        private readonly int _capacity;

        private bool _hasSpeed;
        private int _lastSpeedKmh = int.MinValue;
        private int _lastGearIndex = int.MinValue;
        private float _lastSpeedArcFill = -1f;

        private bool _hasOccupancy;
        private int _lastPassengerCount = int.MinValue;
        private int _lastOccupancyZone = -1;

        private bool _hasDoors;
        private bool _lastDoorsOpen;
        private float _doorsOpenSeconds;

        private bool _hasStress;
        private float _lastStressNormalized = -1f;
        private StressThresholdZone _lastStressZone = (StressThresholdZone)(-1);
        private bool _lastStressMaxed;

        private bool _hasHorn;
        private bool _lastHornReady;
        private int _lastHornTenths = int.MinValue;
        private float _lastHornCooldownFill = -1f;
        private int _lastHornTier = -1;

        private bool _hasLimiter;
        private bool _lastLimiterEnabled;
        private int _lastLimitKmh = int.MinValue;
        private bool _lastSpeeding;

        private bool _hasInputMode;
        private InputDeviceMode _lastInputMode;

        /// <summary>Franja de jugador asociada al conjunto.</summary>
        public CoopPlayerSlot Slot { get; }

        /// <summary>Panel de indicadores circulares del jugador.</summary>
        public GameObject StatusPanel { get; }

        /// <summary>Panel del velocimetro del jugador.</summary>
        public GameObject SpeedometerPanel { get; }

        /// <summary>Controlador del minimapa del jugador.</summary>
        public MinimapController MinimapController { get; }

        /// <summary>Grupo de notificacion de recolocacion del jugador.</summary>
        public CanvasGroup RepositionPromptGroup { get; }

        public TMP_Text SpeedValueText { get; private set; }
        public TMP_Text SpeedUnitText { get; private set; }
        public TMP_Text GearText { get; private set; }
        public Image SpeedArcFill { get; private set; }

        public Image PassengersCircleBackground { get; private set; }
        public Image PassengersAlertRing { get; private set; }
        public TMP_Text PassengersCircleText { get; private set; }
        public Image PassengersSilhouetteIcon { get; private set; }

        public Image DoorsCircleBackground { get; private set; }
        public Image DoorsAlertRing { get; private set; }
        public Image DoorsStateIcon { get; private set; }
        public GameObject DoorsKeyBadge { get; private set; }
        public GameObject DoorsGamepadBadge { get; private set; }

        public Image StressCircleBackground { get; private set; }
        public Image StressRingFill { get; private set; }
        public Image StressFaceIcon { get; private set; }

        public Image HornCircleBackground { get; private set; }
        public Image HornContourFill { get; private set; }
        public Image HornIcon { get; private set; }
        public GameObject HornKeyBadge { get; private set; }
        public GameObject HornGamepadBadge { get; private set; }

        public Image SpeedLimiterBackground { get; private set; }
        public Image SpeedLimiterAlertRing { get; private set; }
        public TMP_Text SpeedLimiterValueText { get; private set; }
        public GameObject SpeedLimiterKeyBadge { get; private set; }
        public GameObject SpeedLimiterGamepadBadge { get; private set; }

        private CoopHudPlayerPanelSet(
            CoopPlayerSlot slot,
            GameObject statusPanel,
            GameObject speedometerPanel,
            MinimapController minimapController,
            CanvasGroup repositionPromptGroup,
            CampusUiThemeAsset theme,
            Sprite doorsClosedSprite,
            Sprite doorsOpenSprite,
            Sprite faceHappySprite,
            Sprite faceNeutralSprite,
            Sprite faceStressedSprite,
            float alertBlinkSpeed,
            int capacity)
        {
            Slot = slot;
            StatusPanel = statusPanel;
            SpeedometerPanel = speedometerPanel;
            MinimapController = minimapController;
            RepositionPromptGroup = repositionPromptGroup;
            _theme = theme != null ? theme : CampusUiThemeAsset.Resolve(null);
            _doorsClosedSprite = doorsClosedSprite;
            _doorsOpenSprite = doorsOpenSprite;
            _faceHappySprite = faceHappySprite;
            _faceNeutralSprite = faceNeutralSprite;
            _faceStressedSprite = faceStressedSprite;
            _alertBlinkSpeed = Mathf.Max(0.01f, alertBlinkSpeed);
            _capacity = capacity > 0 ? capacity : 40;

            ResolveStatusBindings();
            ResolveSpeedometerBindings();
        }

        /// <summary>
        /// Crea el conjunto de paneles de un jugador resolviendo sus componentes por nombre.
        /// </summary>
        public static CoopHudPlayerPanelSet Create(
            CoopPlayerSlot slot,
            GameObject statusPanel,
            GameObject speedometerPanel,
            MinimapController minimapController,
            CanvasGroup repositionPromptGroup,
            CampusUiThemeAsset theme,
            Sprite doorsClosedSprite,
            Sprite doorsOpenSprite,
            Sprite faceHappySprite,
            Sprite faceNeutralSprite,
            Sprite faceStressedSprite,
            float alertBlinkSpeed,
            int capacity)
        {
            return new CoopHudPlayerPanelSet(
                slot,
                statusPanel,
                speedometerPanel,
                minimapController,
                repositionPromptGroup,
                theme,
                doorsClosedSprite,
                doorsOpenSprite,
                faceHappySprite,
                faceNeutralSprite,
                faceStressedSprite,
                alertBlinkSpeed,
                capacity);
        }

        private void ResolveStatusBindings()
        {
            if (StatusPanel == null)
            {
                return;
            }

            Transform root = StatusPanel.transform;

            PassengersCircleBackground = Resolve<Image>(root, "Img_PassengersCircleBg");
            PassengersAlertRing = Resolve<Image>(root, "Img_PassengersAlertRing");
            PassengersCircleText = Resolve<TMP_Text>(root, "Text_OccupancyValue");
            PassengersSilhouetteIcon = Resolve<Image>(root, "Icon_PassengerSilhouette");

            DoorsCircleBackground = Resolve<Image>(root, "Img_DoorsCircleBg");
            DoorsAlertRing = Resolve<Image>(root, "Img_DoorsAlertRing");
            DoorsStateIcon = Resolve<Image>(root, "Icon_DoubleDoors");
            DoorsKeyBadge = ResolveGameObject(root, "Badge_DoorsKey");
            DoorsGamepadBadge = ResolveGameObject(root, "Badge_DoorsGamepad");

            StressCircleBackground = Resolve<Image>(root, "Img_StressCircleBg");
            StressRingFill = Resolve<Image>(root, "Img_StressRingFill");
            StressFaceIcon = Resolve<Image>(root, "Icon_StressFace");

            HornCircleBackground = Resolve<Image>(root, "Img_HornCircleBg");
            HornContourFill = Resolve<Image>(root, "Img_HornContourFill");
            HornIcon = Resolve<Image>(root, "Icon_Horn");
            HornKeyBadge = ResolveGameObject(root, "Badge_HornKey");
            HornGamepadBadge = ResolveGameObject(root, "Badge_HornGamepad");

            SpeedLimiterBackground = Resolve<Image>(root, "Img_SpeedLimiterBg");
            SpeedLimiterAlertRing = Resolve<Image>(root, "Img_SpeedLimiterAlertRing");
            SpeedLimiterValueText = Resolve<TMP_Text>(root, "Text_SpeedLimiterValue");
            SpeedLimiterKeyBadge = ResolveGameObject(root, "Badge_Key_X");
            SpeedLimiterGamepadBadge = ResolveGameObject(root, "Badge_SpeedLimiterGamepad");
        }

        private void ResolveSpeedometerBindings()
        {
            if (SpeedometerPanel == null)
            {
                return;
            }

            Transform root = SpeedometerPanel.transform;
            SpeedValueText = Resolve<TMP_Text>(root, "Text_SpeedValue");
            SpeedUnitText = Resolve<TMP_Text>(root, "Text_SpeedUnit");
            GearText = Resolve<TMP_Text>(root, "Text_GearValue");
            SpeedArcFill = Resolve<Image>(root, "Img_SpeedoArcFill");
        }

        /// <summary>Refresca el velocimetro del jugador con dirty-checking.</summary>
        public void UpdateSpeedometer(BusController bus)
        {
            int speed = bus != null ? Mathf.RoundToInt(bus.CurrentSpeedKmh) : 0;
            int gearIndex = bus != null ? bus.CurrentGear : 0;
            float maxSpeed = bus != null && bus.EffectiveMaxSpeedKmh > 0f ? bus.EffectiveMaxSpeedKmh : 60f;
            float t = Mathf.Clamp01(speed / maxSpeed);
            float targetArcFill = Mathf.Lerp(
                DrivingHUDController.SpeedArcStartFill,
                DrivingHUDController.SpeedArcEndFill,
                t);

            bool speedOrGearChanged = !_hasSpeed || speed != _lastSpeedKmh || gearIndex != _lastGearIndex;
            bool arcChanged = !_hasSpeed || Mathf.Abs(targetArcFill - _lastSpeedArcFill) > 0.001f;

            if (!speedOrGearChanged && !arcChanged)
            {
                return;
            }

            if (speedOrGearChanged)
            {
                string speedText = speed.ToString(InvariantCulture);
                if (SpeedValueText != null)
                {
                    SpeedValueText.text = speedText;
                }

                if (SpeedUnitText != null && !_hasSpeed)
                {
                    SpeedUnitText.text = "KM/H";
                }

                if (GearText != null)
                {
                    GearText.text = GetGearString(gearIndex);
                }

                _lastSpeedKmh = speed;
                _lastGearIndex = gearIndex;
            }

            if (arcChanged && SpeedArcFill != null)
            {
                SpeedArcFill.fillAmount = targetArcFill;
            }

            _lastSpeedArcFill = targetArcFill;
            _hasSpeed = true;
        }

        /// <summary>Refresca los indicadores de estado del jugador con dirty-checking.</summary>
        public void UpdateStatus(ShiftSessionController session, BusController bus)
        {
            if (session == null)
            {
                return;
            }

            UpdateOccupancy(session);
            UpdateDoors(session, bus);
            UpdateStress(session);
            UpdateHorn(session);
            UpdateSpeedLimiter(session);
            UpdateInputBadges(session);
        }

        private void UpdateOccupancy(ShiftSessionController session)
        {
            int count = session.GetPlayerOnBoardCount(Slot);
            float ratio = _capacity > 0 ? Mathf.Clamp01((float)count / _capacity) : 0f;
            int zone = ratio >= 0.8f ? 2 : (ratio >= 0.5f ? 1 : 0);
            bool full = count >= _capacity;

            bool changed = !_hasOccupancy || count != _lastPassengerCount || zone != _lastOccupancyZone;
            ApplyAlertBlink(PassengersAlertRing, full);

            if (!changed)
            {
                return;
            }

            if (PassengersCircleBackground != null)
            {
                PassengersCircleBackground.color = zone == 2
                    ? _theme.AlertRed
                    : (zone == 1 ? _theme.SignalAmber : _theme.BusGreenSoft);
            }

            if (PassengersCircleText != null)
            {
                PassengersCircleText.text = count.ToString(InvariantCulture) + "/" + _capacity.ToString(InvariantCulture);
            }

            _hasOccupancy = true;
            _lastPassengerCount = count;
            _lastOccupancyZone = zone;
        }

        private void UpdateDoors(ShiftSessionController session, BusController bus)
        {
            BusDoorController doors = session.GetPlayerDoorController(Slot);
            bool open = doors != null && (doors.AreDoorsOpen || doors.DoorOpenRatio > 0.05f);

            if (open)
            {
                _doorsOpenSeconds += Time.deltaTime;
            }
            else
            {
                _doorsOpenSeconds = 0f;
            }

            bool moving = bus != null && bus.CurrentSpeedKmh > 1.0f;
            bool alert = open && (_doorsOpenSeconds >= 10.0f || moving);
            ApplyAlertBlink(DoorsAlertRing, alert);

            if (_hasDoors && open == _lastDoorsOpen)
            {
                    return;
            }

            if (DoorsCircleBackground != null)
            {
                DoorsCircleBackground.color = open ? _theme.AlertRed : _theme.BusGreenSoft;
            }

            if (DoorsStateIcon != null)
            {
                Sprite targetSprite = open ? _doorsOpenSprite : _doorsClosedSprite;
                if (targetSprite != null)
                {
                    DoorsStateIcon.sprite = targetSprite;
                }

                DoorsStateIcon.color = _theme.TextOnDark;
            }

            _hasDoors = true;
            _lastDoorsOpen = open;
        }

        private void UpdateStress(ShiftSessionController session)
        {
            StressSnapshot snapshot = session.GetPlayerStressSnapshot(Slot);
            float normalized = Mathf.Clamp01((float)snapshot.Normalized);
            bool maxed = normalized >= 0.999f;

            bool normalizedChanged = !_hasStress || Mathf.Abs(normalized - _lastStressNormalized) > 0.002f;
            bool zoneChanged = !_hasStress || snapshot.Zone != _lastStressZone;
            bool maxedChanged = !_hasStress || maxed != _lastStressMaxed;

            if (!normalizedChanged && !zoneChanged && !maxedChanged)
            {
                if (maxed && StressRingFill != null)
                {
                    StressRingFill.color = GetBlinkingAlertColor();
                }

                return;
            }

            if (StressRingFill != null)
            {
                if (normalizedChanged)
                {
                    StressRingFill.fillAmount = normalized;
                }

                if (maxed)
                {
                    StressRingFill.color = GetBlinkingAlertColor();
                }
                else if (maxedChanged || !_hasStress)
                {
                    StressRingFill.color = _theme.TextOnDark;
                }
            }

            if (zoneChanged)
            {
                Color circleColor;
                Sprite faceSprite;
                switch (snapshot.Zone)
                {
                    case StressThresholdZone.Yellow:
                        circleColor = _theme.SignalAmber;
                        faceSprite = _faceNeutralSprite;
                        break;
                    case StressThresholdZone.Red:
                        circleColor = _theme.AlertRed;
                        faceSprite = _faceStressedSprite;
                        break;
                    default:
                        circleColor = _theme.BusGreenSoft;
                        faceSprite = _faceHappySprite;
                        break;
                }

                if (StressCircleBackground != null)
                {
                    StressCircleBackground.color = circleColor;
                }

                if (StressFaceIcon != null)
                {
                    if (faceSprite != null)
                    {
                        StressFaceIcon.sprite = faceSprite;
                    }

                    StressFaceIcon.color = _theme.TextOnDark;
                }
            }

            _hasStress = true;
            _lastStressNormalized = normalized;
            _lastStressZone = snapshot.Zone;
            _lastStressMaxed = maxed;
        }

        private void UpdateHorn(ShiftSessionController session)
        {
            IHornCooldown horn = session.GetPlayerHorn(Slot);
            HornSnapshot snapshot = horn != null
                ? horn.Snapshot
                : new HornSnapshot(true, 0.0, 3.0, 1.0);

            int remainingTenths = snapshot.IsReady
                ? 0
                : Mathf.RoundToInt((float)snapshot.RemainingCooldownSeconds * 10f);
            float cooldownFill = Mathf.Clamp01((float)snapshot.CooldownProgress);
            int tier = snapshot.IsReady ? 0 : (snapshot.CooldownProgress >= 0.70 ? 1 : 2);

            bool readyChanged = !_hasHorn || snapshot.IsReady != _lastHornReady;
            bool tenthsChanged = !_hasHorn || remainingTenths != _lastHornTenths;
            bool fillChanged = !_hasHorn || Mathf.Abs(cooldownFill - _lastHornCooldownFill) > 0.002f;
            bool tierChanged = !_hasHorn || tier != _lastHornTier;

            if (!readyChanged && !tenthsChanged && !fillChanged && !tierChanged)
            {
                return;
            }

            if (tierChanged && HornCircleBackground != null)
            {
                HornCircleBackground.color = tier == 0
                    ? _theme.BusGreenSoft
                    : (tier == 1 ? _theme.SignalAmber : _theme.AlertRed);
            }

            if ((readyChanged || fillChanged) && HornContourFill != null)
            {
                HornContourFill.fillAmount = snapshot.IsReady ? 0f : Mathf.Clamp01(1f - cooldownFill);
            }

            _hasHorn = true;
            _lastHornReady = snapshot.IsReady;
            _lastHornTenths = remainingTenths;
            _lastHornCooldownFill = cooldownFill;
            _lastHornTier = tier;
        }

        private void UpdateSpeedLimiter(ShiftSessionController session)
        {
            bool enabled = session.IsPlayerSpeedLimiterEnabled(Slot);
            int limitKmh = Mathf.RoundToInt(session.GetPlayerRoadSpeedLimitKmh(Slot));
            bool speeding = session.IsPlayerCurrentlySpeeding(Slot);

            bool enabledChanged = !_hasLimiter || enabled != _lastLimiterEnabled;
            bool limitChanged = !_hasLimiter || limitKmh != _lastLimitKmh;
            bool speedingChanged = !_hasLimiter || speeding != _lastSpeeding;

            if (speeding || _lastSpeeding || !_hasLimiter)
            {
                ApplyAlertBlink(SpeedLimiterAlertRing, speeding);
            }

            if (!enabledChanged && !limitChanged && !speedingChanged)
            {
                return;
            }

            if (enabledChanged && SpeedLimiterBackground != null)
            {
                SpeedLimiterBackground.color = enabled ? _theme.BusGreenSoft : _theme.AlertRed;
            }

            if (limitChanged && SpeedLimiterValueText != null)
            {
                SpeedLimiterValueText.text = limitKmh.ToString(InvariantCulture);
            }

            _hasLimiter = true;
            _lastLimiterEnabled = enabled;
            _lastLimitKmh = limitKmh;
            _lastSpeeding = speeding;
        }

        private void UpdateInputBadges(ShiftSessionController session)
        {
            BusInputReader input = session.GetPlayerInputReader(Slot);
            InputDeviceMode mode = input != null
                ? input.LastActiveInputMode
                : (Slot == CoopPlayerSlot.Player1 ? InputDeviceMode.KeyboardMouse : InputDeviceMode.Gamepad);

            if (_hasInputMode && mode == _lastInputMode)
            {
                return;
            }

            bool isGamepad = mode == InputDeviceMode.Gamepad;
            SetActiveIfChanged(DoorsKeyBadge, !isGamepad);
            SetActiveIfChanged(DoorsGamepadBadge, isGamepad);
            SetActiveIfChanged(HornKeyBadge, !isGamepad);
            SetActiveIfChanged(HornGamepadBadge, isGamepad);
            SetActiveIfChanged(SpeedLimiterKeyBadge, !isGamepad);
            SetActiveIfChanged(SpeedLimiterGamepadBadge, isGamepad);

            _hasInputMode = true;
            _lastInputMode = mode;
        }

        /// <summary>Invalida todas las caches de dirty-checking del conjunto.</summary>
        public void InvalidateCache()
        {
            _hasSpeed = false;
            _lastSpeedKmh = int.MinValue;
            _lastGearIndex = int.MinValue;
            _lastSpeedArcFill = -1f;

            _hasOccupancy = false;
            _lastPassengerCount = int.MinValue;
            _lastOccupancyZone = -1;

            _hasDoors = false;
            _lastDoorsOpen = false;
            _doorsOpenSeconds = 0f;

            _hasStress = false;
            _lastStressNormalized = -1f;
            _lastStressZone = (StressThresholdZone)(-1);
            _lastStressMaxed = false;

            _hasHorn = false;
            _lastHornReady = false;
            _lastHornTenths = int.MinValue;
            _lastHornCooldownFill = -1f;
            _lastHornTier = -1;

            _hasLimiter = false;
            _lastLimiterEnabled = false;
            _lastLimitKmh = int.MinValue;
            _lastSpeeding = false;

            _hasInputMode = false;
        }

        private void ApplyAlertBlink(Image alertRing, bool isActive)
        {
            if (alertRing == null)
            {
                return;
            }

            if (isActive)
            {
                if (!alertRing.enabled)
                {
                    alertRing.enabled = true;
                }

                alertRing.color = GetBlinkingAlertColor();
            }
            else if (alertRing.enabled)
            {
                alertRing.enabled = false;
            }
        }

        private Color GetBlinkingAlertColor()
        {
            float pulse = (Mathf.Sin(Time.time * _alertBlinkSpeed) + 1f) * 0.5f;
            Color color = _theme.SignalAmber;
            color.a = Mathf.Lerp(0.18f, 1.0f, pulse);
            return color;
        }

        private static void SetActiveIfChanged(GameObject target, bool active)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }

        private static string GetGearString(int gearIndex)
        {
            if (gearIndex < 0)
            {
                return "R";
            }

            if (gearIndex == 0)
            {
                return "N";
            }

            return gearIndex <= 9 ? gearIndex.ToString(InvariantCulture) : gearIndex.ToString(InvariantCulture);
        }

        private static T Resolve<T>(Transform root, string name) where T : Component
        {
            Transform child = FindDeepChild(root, name);
            return child != null ? child.GetComponent<T>() : null;
        }

        private static GameObject ResolveGameObject(Transform root, string name)
        {
            Transform child = FindDeepChild(root, name);
            return child != null ? child.gameObject : null;
        }

        private static Transform FindDeepChild(Transform root, string name)
        {
            if (root == null)
            {
                return null;
            }

            if (root.name == name)
            {
                return root;
            }

            for (int i = 0; i < root.childCount; i++)
            {
                Transform found = FindDeepChild(root.GetChild(i), name);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
