using System.Collections.Generic;
using CampusBusDriver.Core.Traffic;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Traffic
{
    [TestFixture]
    public sealed class TrafficTrajectoryNameParserTests
    {
        private TrafficTrajectoryNameParser _parser;

        [SetUp]
        public void SetUp()
        {
            _parser = new TrafficTrajectoryNameParser();
        }

        [Test]
        public void Parse_StandardIdaSep_ExtractsAllFieldsWithoutWarnings()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Ida_01_Canovas_1c_Sep_30kmh", diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Ida));
            Assert.That(spec.OrderNumber, Is.EqualTo(1));
            Assert.That(spec.ZoneName, Is.EqualTo("Canovas"));
            Assert.That(spec.LaneCount, Is.EqualTo(1));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Sep));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(30f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(spec.IsClosedLoop, Is.False);
            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void Parse_StandardVueltaDual_ExtractsAllFieldsWithoutWarnings()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Vuelta_22_Derecho_2c_Dual_90kmh", diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Vuelta));
            Assert.That(spec.OrderNumber, Is.EqualTo(22));
            Assert.That(spec.ZoneName, Is.EqualTo("Derecho"));
            Assert.That(spec.LaneCount, Is.EqualTo(2));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Dual));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(90f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(spec.IsClosedLoop, Is.False);
            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void Parse_StandardRotondaManual_ExtractsAllFieldsAndClosedLoop()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Rotonda_Campus1_1c_Manual_20kmh", diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Rotonda));
            Assert.That(spec.OrderNumber, Is.EqualTo(0));
            Assert.That(spec.ZoneName, Is.EqualTo("Campus1"));
            Assert.That(spec.LaneCount, Is.EqualTo(1));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Manual));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(20f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(spec.IsClosedLoop, Is.True);
            Assert.That(diagnostics, Is.Empty);
        }

        [TestCase("Ida_05_Plaza_de_America_2c_Comp_45kmh")]
        [TestCase("iDa_05_Plaza_de_America_2C_cOmP_45KMH")]
        public void Parse_CaseInsensitiveAndMultiTokenZone_PreservesZoneAndParsesTokens(string rawName)
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse(rawName, diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Ida));
            Assert.That(spec.OrderNumber, Is.EqualTo(5));
            Assert.That(spec.ZoneName, Is.EqualTo("Plaza_de_America"));
            Assert.That(spec.LaneCount, Is.EqualTo(2));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Comp));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(45f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void Parse_MissingSpeedInIdaAndVuelta_UsesDefault40AndEmitsWarning()
        {
            var idaDiagnostics = new List<TrafficValidationDiagnostic>();
            TrafficTrajectorySpec idaSpec = _parser.Parse("Ida_03_Hernan_Cortes_1c_Sep", idaDiagnostics);

            Assert.That(idaSpec.SpeedLimitKmh, Is.EqualTo(40f).Within(0.01f));
            Assert.That(idaSpec.HasExplicitSpeedLimit, Is.False);
            Assert.That(idaDiagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_NO_SPEED"));

            var vueltaDiagnostics = new List<TrafficValidationDiagnostic>();
            TrafficTrajectorySpec vueltaSpec = _parser.Parse("Vuelta_04_Delicias_2c_Comp", vueltaDiagnostics);

            Assert.That(vueltaSpec.SpeedLimitKmh, Is.EqualTo(40f).Within(0.01f));
            Assert.That(vueltaSpec.HasExplicitSpeedLimit, Is.False);
            Assert.That(vueltaDiagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_NO_SPEED"));
        }

        [Test]
        public void Parse_MissingSpeedInRotonda_UsesDefault50AndEmitsWarning()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Rotonda_Campus2_1c_Manual", diagnostics);

            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(50f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.False);
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_NO_SPEED"));
        }

        [TestCase("Ida_02_Campus_1c_Sep_5kmh", 10f)]
        [TestCase("Vuelta_02_Campus_1c_Sep_180kmh", 120f)]
        public void Parse_SpeedOutOfRange_ClampsAndEmitsWarningWithoutThrowing(string rawName, float expectedClamped)
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse(rawName, diagnostics);

            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(expectedClamped).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_SPEED_RANGE"));
        }

        [Test]
        public void Parse_UnknownDirectionAndTrailingToken_EmitsWarningsWithoutThrowing()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Desconocido_01_Zona_1c_Sep_40kmh_Extra", diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Ida));
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_DIRECTION"));
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_TOKEN"));
        }

        [TestCase("")]
        [TestCase(null)]
        public void Parse_EmptyOrNullName_ReturnsSafeDefaultsWithWarning(string rawName)
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse(rawName, diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Ida));
            Assert.That(spec.ZoneName, Is.EqualTo("SinZona"));
            Assert.That(spec.LaneCount, Is.EqualTo(1));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Sep));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(40f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.False);
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_EMPTY"));
        }

        [Test]
        public void Parse_AfluenteWithOrderAndExplicitSpeed_ExtractsAllFieldsWithoutWarnings()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Afluente_01_Zona_1c_Manual_30kmh", diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Afluente));
            Assert.That(spec.OrderNumber, Is.EqualTo(1));
            Assert.That(spec.ZoneName, Is.EqualTo("Zona"));
            Assert.That(spec.LaneCount, Is.EqualTo(1));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Manual));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(30f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(spec.IsClosedLoop, Is.False);
            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void Parse_AfluenteWithoutOrderAndSepLayout_ExtractsFieldsWithoutOrderWarning()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Afluente_Zona_1c_Sep_40kmh", diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Afluente));
            Assert.That(spec.OrderNumber, Is.EqualTo(0));
            Assert.That(spec.ZoneName, Is.EqualTo("Zona"));
            Assert.That(spec.LaneCount, Is.EqualTo(1));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Sep));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(40f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(spec.IsClosedLoop, Is.False);
            Assert.That(diagnostics, Is.Empty);
        }

        [Test]
        public void Parse_AfluenteWithoutSpeed_DefaultsToManual30KmhAndEmitsNoSpeedWarning()
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse("Afluente_SinVelocidad", diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(TrafficDirectionKind.Afluente));
            Assert.That(spec.OrderNumber, Is.EqualTo(0));
            Assert.That(spec.ZoneName, Is.EqualTo("SinVelocidad"));
            Assert.That(spec.LaneCount, Is.EqualTo(1));
            Assert.That(spec.LayoutKind, Is.EqualTo(TrafficRoadLayoutKind.Manual));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(30f).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.False);
            Assert.That(spec.IsClosedLoop, Is.False);
            Assert.That(diagnostics, Has.Some.Matches<TrafficValidationDiagnostic>(
                d => d.Severity == TrafficDiagnosticSeverity.Warning && d.Code == "TRAFFIC_NAME_NO_SPEED"));
            Assert.That(diagnostics, Has.None.Matches<TrafficValidationDiagnostic>(
                d => d.Code == "TRAFFIC_NAME_ORDER_MISSING"));
        }

        [TestCase("Ida_07B_Zona_1c_Sep_40kmh", TrafficDirectionKind.Ida, 7, 1, TrafficRoadLayoutKind.Sep, 40f)]
        [TestCase("Vuelta_30C_Zona_2c_Comp_50kmh", TrafficDirectionKind.Vuelta, 30, 2, TrafficRoadLayoutKind.Comp, 50f)]
        public void Parse_AlphanumericOrderToken_ParsesNumericOrderWithoutOrderMissingWarning(
            string rawName,
            TrafficDirectionKind expectedDirection,
            int expectedOrder,
            int expectedLanes,
            TrafficRoadLayoutKind expectedLayout,
            float expectedSpeed)
        {
            var diagnostics = new List<TrafficValidationDiagnostic>();

            TrafficTrajectorySpec spec = _parser.Parse(rawName, diagnostics);

            Assert.That(spec.Direction, Is.EqualTo(expectedDirection));
            Assert.That(spec.OrderNumber, Is.EqualTo(expectedOrder));
            Assert.That(spec.ZoneName, Is.EqualTo("Zona"));
            Assert.That(spec.LaneCount, Is.EqualTo(expectedLanes));
            Assert.That(spec.LayoutKind, Is.EqualTo(expectedLayout));
            Assert.That(spec.SpeedLimitKmh, Is.EqualTo(expectedSpeed).Within(0.01f));
            Assert.That(spec.HasExplicitSpeedLimit, Is.True);
            Assert.That(diagnostics, Is.Empty);
        }
    }
}
