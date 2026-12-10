using CampusBusDriver.Core.Persistence;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Persistence
{
    /// <summary>
    /// Pruebas unitarias del validador y sanitizador de preferencias de usuario (INT-04).
    /// </summary>
    [TestFixture]
    public sealed class SaveSettingsValidatorTests
    {
        private const float Tolerance = 1e-6f;

        [Test]
        public void Sanitize_NullSettings_ReturnsFactoryDefaults()
        {
            SaveSettingsData defaults = SaveSettingsData.CreateDefault();
            SaveSettingsData result = SaveSettingsValidator.Sanitize(null);

            Assert.That(result, Is.Not.Null);
            Assert.That(result.SchemaVersion, Is.EqualTo(SaveSettingsData.CurrentSchemaVersion));
            Assert.That(result.MasterVolume, Is.EqualTo(defaults.MasterVolume).Within(Tolerance));
            Assert.That(result.MusicVolume, Is.EqualTo(defaults.MusicVolume).Within(Tolerance));
            Assert.That(result.SfxVolume, Is.EqualTo(defaults.SfxVolume).Within(Tolerance));
            Assert.That(result.FullScreen, Is.EqualTo(defaults.FullScreen));
            Assert.That(result.QualityLevelIndex, Is.EqualTo(defaults.QualityLevelIndex));
            Assert.That(result.CameraSensitivity, Is.EqualTo(defaults.CameraSensitivity).Within(Tolerance));
            Assert.That(result.InverseSteering, Is.EqualTo(defaults.InverseSteering));
            Assert.That(defaults.HideShiftStartHelp, Is.False);
            Assert.That(result.HideShiftStartHelp, Is.EqualTo(defaults.HideShiftStartHelp));
        }

        [Test]
        public void Sanitize_ClampsVolumesToUnitRange()
        {
            var source = new SaveSettingsData
            {
                MasterVolume = -0.5f,
                MusicVolume = 1.75f,
                SfxVolume = 0.42f
            };

            SaveSettingsData result = SaveSettingsValidator.Sanitize(source);

            Assert.That(result.MasterVolume, Is.EqualTo(SaveSettingsValidator.MinVolume).Within(Tolerance));
            Assert.That(result.MusicVolume, Is.EqualTo(SaveSettingsValidator.MaxVolume).Within(Tolerance));
            Assert.That(result.SfxVolume, Is.EqualTo(0.42f).Within(Tolerance));
        }

        [Test]
        public void Sanitize_NonFiniteFloats_FallbackToFactoryDefaults()
        {
            SaveSettingsData defaults = SaveSettingsData.CreateDefault();
            var source = new SaveSettingsData
            {
                MasterVolume = float.NaN,
                MusicVolume = float.PositiveInfinity,
                SfxVolume = float.NegativeInfinity,
                CameraSensitivity = float.NaN
            };

            SaveSettingsData result = SaveSettingsValidator.Sanitize(source);

            Assert.That(result.MasterVolume, Is.EqualTo(defaults.MasterVolume).Within(Tolerance));
            Assert.That(result.MusicVolume, Is.EqualTo(defaults.MusicVolume).Within(Tolerance));
            Assert.That(result.SfxVolume, Is.EqualTo(defaults.SfxVolume).Within(Tolerance));
            Assert.That(result.CameraSensitivity, Is.EqualTo(defaults.CameraSensitivity).Within(Tolerance));

            var infSensitivity = new SaveSettingsData { CameraSensitivity = float.PositiveInfinity };
            Assert.That(
                SaveSettingsValidator.Sanitize(infSensitivity).CameraSensitivity,
                Is.EqualTo(defaults.CameraSensitivity).Within(Tolerance));
        }

        [Test]
        public void Sanitize_ClampsQualityLevelIndexToAllowedBounds()
        {
            var belowZero = new SaveSettingsData { QualityLevelIndex = -3 };
            var aboveMax = new SaveSettingsData { QualityLevelIndex = 10 };
            var withinRange = new SaveSettingsData { QualityLevelIndex = 3 };

            Assert.That(SaveSettingsValidator.Sanitize(belowZero, maxQualityLevelIndex: 4).QualityLevelIndex, Is.EqualTo(0));
            Assert.That(SaveSettingsValidator.Sanitize(aboveMax, maxQualityLevelIndex: 4).QualityLevelIndex, Is.EqualTo(4));
            Assert.That(SaveSettingsValidator.Sanitize(withinRange, maxQualityLevelIndex: 4).QualityLevelIndex, Is.EqualTo(3));
            Assert.That(SaveSettingsValidator.Sanitize(aboveMax, maxQualityLevelIndex: -2).QualityLevelIndex, Is.EqualTo(0));
        }

        [Test]
        public void Sanitize_ClampsCameraSensitivityToExpectedRange()
        {
            var tooLow = new SaveSettingsData { CameraSensitivity = 0.05f };
            var tooHigh = new SaveSettingsData { CameraSensitivity = 9.5f };
            var valid = new SaveSettingsData { CameraSensitivity = 1.65f };

            Assert.That(
                SaveSettingsValidator.Sanitize(tooLow).CameraSensitivity,
                Is.EqualTo(SaveSettingsValidator.MinCameraSensitivity).Within(Tolerance));
            Assert.That(
                SaveSettingsValidator.Sanitize(tooHigh).CameraSensitivity,
                Is.EqualTo(SaveSettingsValidator.MaxCameraSensitivity).Within(Tolerance));
            Assert.That(
                SaveSettingsValidator.Sanitize(valid).CameraSensitivity,
                Is.EqualTo(1.65f).Within(Tolerance));
        }

        [Test]
        public void Sanitize_PreservesBooleanFlagsAndDoesNotMutateSource()
        {
            var source = new SaveSettingsData
            {
                SchemaVersion = 99,
                MasterVolume = 2.5f,
                MusicVolume = -1.0f,
                SfxVolume = float.NaN,
                FullScreen = false,
                QualityLevelIndex = 12,
                CameraSensitivity = 0.1f,
                InverseSteering = true,
                HideShiftStartHelp = true
            };

            SaveSettingsData result = SaveSettingsValidator.Sanitize(source, maxQualityLevelIndex: 4);

            Assert.That(result, Is.Not.SameAs(source));
            Assert.That(result.SchemaVersion, Is.EqualTo(SaveSettingsData.CurrentSchemaVersion));
            Assert.That(result.FullScreen, Is.False);
            Assert.That(result.InverseSteering, Is.True);
            Assert.That(result.HideShiftStartHelp, Is.True);

            Assert.That(source.SchemaVersion, Is.EqualTo(99));
            Assert.That(source.MasterVolume, Is.EqualTo(2.5f));
            Assert.That(source.MusicVolume, Is.EqualTo(-1.0f));
            Assert.That(float.IsNaN(source.SfxVolume), Is.True);
            Assert.That(source.FullScreen, Is.False);
            Assert.That(source.QualityLevelIndex, Is.EqualTo(12));
            Assert.That(source.CameraSensitivity, Is.EqualTo(0.1f));
            Assert.That(source.InverseSteering, Is.True);
            Assert.That(source.HideShiftStartHelp, Is.True);
        }

        [Test]
        public void CreateDefault_HideShiftStartHelpIsFalse()
        {
            SaveSettingsData defaults = SaveSettingsData.CreateDefault();

            Assert.That(defaults.HideShiftStartHelp, Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Clone_PreservesHideShiftStartHelp(bool hideShiftStartHelp)
        {
            var source = new SaveSettingsData
            {
                HideShiftStartHelp = hideShiftStartHelp
            };

            SaveSettingsData clone = source.Clone();

            Assert.That(clone, Is.Not.SameAs(source));
            Assert.That(clone.HideShiftStartHelp, Is.EqualTo(hideShiftStartHelp));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Sanitize_PreservesHideShiftStartHelpWithoutMutatingSource(bool hideShiftStartHelp)
        {
            var source = new SaveSettingsData
            {
                MasterVolume = 2.0f,
                HideShiftStartHelp = hideShiftStartHelp
            };

            SaveSettingsData result = SaveSettingsValidator.Sanitize(source);

            Assert.That(result, Is.Not.SameAs(source));
            Assert.That(result.HideShiftStartHelp, Is.EqualTo(hideShiftStartHelp));
            Assert.That(source.MasterVolume, Is.EqualTo(2.0f));
            Assert.That(source.HideShiftStartHelp, Is.EqualTo(hideShiftStartHelp));
        }

        [Test]
        public void GamepadCameraSensitivity_DefaultIsOne()
        {
            SaveSettingsData defaults = SaveSettingsData.CreateDefault();
            SaveSettingsData sanitizedNull = SaveSettingsValidator.Sanitize(null);

            Assert.That(defaults.GamepadCameraSensitivity, Is.EqualTo(1.0f).Within(Tolerance));
            Assert.That(sanitizedNull.GamepadCameraSensitivity, Is.EqualTo(1.0f).Within(Tolerance));
        }

        [TestCase(0f)]
        [TestCase(-0.5f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(float.NegativeInfinity)]
        public void Sanitize_GamepadCameraSensitivity_NonPositiveOrNonFinite_FallbacksToDefault(float rawValue)
        {
            var source = new SaveSettingsData { GamepadCameraSensitivity = rawValue };

            SaveSettingsData result = SaveSettingsValidator.Sanitize(source);

            Assert.That(result.GamepadCameraSensitivity, Is.EqualTo(1.0f).Within(Tolerance));
        }

        [Test]
        public void Sanitize_GamepadCameraSensitivity_ClampsToExpectedRange()
        {
            var tooLow = new SaveSettingsData { GamepadCameraSensitivity = 0.1f };
            var tooHigh = new SaveSettingsData { GamepadCameraSensitivity = 5.0f };
            var valid = new SaveSettingsData { GamepadCameraSensitivity = 1.75f };

            Assert.That(
                SaveSettingsValidator.Sanitize(tooLow).GamepadCameraSensitivity,
                Is.EqualTo(SaveSettingsValidator.MinCameraSensitivity).Within(Tolerance));
            Assert.That(
                SaveSettingsValidator.Sanitize(tooHigh).GamepadCameraSensitivity,
                Is.EqualTo(SaveSettingsValidator.MaxCameraSensitivity).Within(Tolerance));
            Assert.That(
                SaveSettingsValidator.Sanitize(valid).GamepadCameraSensitivity,
                Is.EqualTo(1.75f).Within(Tolerance));
        }

        [Test]
        public void Clone_PreservesGamepadCameraSensitivity()
        {
            var source = new SaveSettingsData
            {
                GamepadCameraSensitivity = 2.25f
            };

            SaveSettingsData clone = source.Clone();

            Assert.That(clone, Is.Not.SameAs(source));
            Assert.That(clone.GamepadCameraSensitivity, Is.EqualTo(2.25f).Within(Tolerance));
        }
    }
}
