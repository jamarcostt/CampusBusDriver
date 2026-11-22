using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Route;
using NUnit.Framework;

namespace CampusBusDriver.Tests.EditMode.Route
{
    /// <summary>
    /// Verifica la definición de línea y paradas (JUG-11).
    /// </summary>
    [TestFixture]
    public sealed class RouteDefinitionTests
    {
        [Test]
        public void CreateLineaCampus_HasSixStopsInOrder()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            Assert.That(route.LineId, Is.EqualTo("LC"));
            Assert.That(route.LineName, Is.EqualTo("Línea Campus"));
            Assert.That(route.StopCount, Is.EqualTo(6));

            string[] expectedIds = { "LC-01", "LC-02", "LC-03", "LC-04", "LC-05", "LC-06" };
            string[] expectedNames = { "Cánovas", "Hacienda", "Plaza de América", "Campus Universitario", "Ronda del Carmen", "San Blas" };

            for (int i = 0; i < expectedIds.Length; i++)
            {
                StopDefinition stop = route.GetStop(i);
                Assert.That(stop.Id, Is.EqualTo(expectedIds[i]));
                Assert.That(stop.DisplayName, Is.EqualTo(expectedNames[i]));
                Assert.That(stop.Order, Is.EqualTo(i));
            }
        }

        [Test]
        public void GetStop_ReturnsExpectedStop()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            StopDefinition stop = route.GetStop(3);

            Assert.That(stop.Id, Is.EqualTo("LC-04"));
            Assert.That(stop.DisplayName, Is.EqualTo("Campus Universitario"));
            Assert.That(stop.Order, Is.EqualTo(3));
        }

        [Test]
        public void GetStop_OutOfRange_Throws()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            Assert.Throws<ArgumentOutOfRangeException>(() => route.GetStop(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => route.GetStop(6));
        }

        [Test]
        public void TryGetStop_Existing_ReturnsTrue()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            bool found = route.TryGetStop("LC-05", out StopDefinition stop);

            Assert.That(found, Is.True);
            Assert.That(stop.DisplayName, Is.EqualTo("Ronda del Carmen"));
        }

        [Test]
        public void TryGetStop_Missing_ReturnsFalse()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            bool found = route.TryGetStop("LC-99", out StopDefinition stop);

            Assert.That(found, Is.False);
            Assert.That(stop.Id, Is.Null);
        }

        [Test]
        public void IndexOf_ReturnsCorrectIndex()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            Assert.That(route.IndexOf("LC-01"), Is.EqualTo(0));
            Assert.That(route.IndexOf("LC-06"), Is.EqualTo(5));
        }

        [Test]
        public void IndexOf_Missing_ReturnsMinusOne()
        {
            RouteDefinition route = RouteDefinition.CreateLineaCampus();

            Assert.That(route.IndexOf("LC-99"), Is.EqualTo(-1));
            Assert.That(route.IndexOf(null), Is.EqualTo(-1));
        }

        [Test]
        public void DuplicateIds_Throw()
        {
            var stops = new[]
            {
                new StopDefinition("A", "Primera", 0),
                new StopDefinition("A", "Segunda", 1)
            };

            Assert.Throws<ArgumentException>(() => new RouteDefinition("L", "Línea", stops));
        }

        [Test]
        public void LessThanTwoStops_Throw()
        {
            var oneStop = new[] { new StopDefinition("A", "Primera", 0) };

            Assert.Throws<ArgumentException>(() => new RouteDefinition("L", "Línea", oneStop));
            Assert.Throws<ArgumentException>(() => new RouteDefinition("L", "Línea", Array.Empty<StopDefinition>()));
        }

        [Test]
        public void NonContiguousOrder_Throw()
        {
            var stops = new[]
            {
                new StopDefinition("A", "Primera", 0),
                new StopDefinition("B", "Segunda", 2)
            };

            Assert.Throws<ArgumentException>(() => new RouteDefinition("L", "Línea", stops));
        }

        [Test]
        public void Stops_IsImmutableCopy()
        {
            var input = new List<StopDefinition>
            {
                new StopDefinition("A", "Primera", 0),
                new StopDefinition("B", "Segunda", 1)
            };

            var route = new RouteDefinition("L", "Línea", input);

            input.Add(new StopDefinition("C", "Tercera", 2));
            input[0] = new StopDefinition("Z", "Cambiada", 0);

            Assert.That(route.StopCount, Is.EqualTo(2));
            Assert.That(route.GetStop(0).Id, Is.EqualTo("A"));
            Assert.That(route.GetStop(1).Id, Is.EqualTo("B"));
        }
    }
}
