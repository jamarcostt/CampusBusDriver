using System;
using System.Collections.Generic;
using CampusBusDriver.Core.Traffic.Simulation;
using UnityEngine;

namespace CampusBusDriver.Runtime.Traffic
{
    /// <summary>
    /// Pool pre-instanciado sin asignaciones en caliente (TEC-01) para agentes de tráfico.
    /// </summary>
    public sealed class TrafficVehiclePool
    {
        private readonly Stack<TrafficVehicleAgent> _available = new Stack<TrafficVehicleAgent>();
        private readonly HashSet<TrafficVehicleAgent> _allInstances = new HashSet<TrafficVehicleAgent>();
        private readonly HashSet<TrafficVehicleAgent> _activeInstances = new HashSet<TrafficVehicleAgent>();
        private readonly List<TrafficVehicleAgent> _indexedInstances = new List<TrafficVehicleAgent>();

        public int Capacity { get; private set; }
        public int ActiveCount => _activeInstances.Count;
        public int AvailableCount => _available.Count;
        public int TotalInstantiations { get; private set; }

        /// <summary>
        /// Pre-instancia <paramref name="capacity"/> agentes inactivos bajo <paramref name="container"/>.
        /// </summary>
        public void Initialize(TrafficVehicleAgent prefab, Transform container, int capacity)
        {
            if (prefab == null)
            {
                throw new ArgumentNullException(nameof(prefab));
            }

            if (capacity < 0)
            {
                capacity = 0;
            }

            Clear();
            Capacity = capacity;

            for (int i = 0; i < capacity; i++)
            {
                TrafficVehicleAgent instance = UnityEngine.Object.Instantiate(prefab, container);
                instance.name = "Coche_Trafico";
                instance.DeactivateToPool();
                TotalInstantiations++;
                _allInstances.Add(instance);
                _indexedInstances.Add(instance);
                _available.Push(instance);
            }

            if (!AreDrivingLayersMutuallyIgnored())
            {
                for (int i = 0; i < _indexedInstances.Count; i++)
                {
                    BoxCollider colI = _indexedInstances[i] != null ? _indexedInstances[i].BoxCollider : null;
                    if (colI == null) continue;

                    for (int j = i + 1; j < _indexedInstances.Count; j++)
                    {
                        BoxCollider colJ = _indexedInstances[j] != null ? _indexedInstances[j].BoxCollider : null;
                        if (colJ != null)
                        {
                            Physics.IgnoreCollision(colI, colJ, true);
                        }
                    }
                }
            }
        }

        private static bool AreDrivingLayersMutuallyIgnored()
        {
            return TrafficLayerNames.TryGetLayer(TrafficLayerNames.TrafficDriving, out int drivingLayer) &&
                   Physics.GetIgnoreLayerCollision(drivingLayer, drivingLayer);
        }

        /// <summary>
        /// Activa o desactiva el aislamiento de colisiones físicas entre un agente y sus pares en conducción.
        /// </summary>
        public void SetDrivingCollisionIsolation(TrafficVehicleAgent agent, bool isolateFromDrivingPeers)
        {
            if (agent == null || agent.BoxCollider == null)
            {
                return;
            }

            if (AreDrivingLayersMutuallyIgnored())
            {
                return;
            }

            BoxCollider agentCol = agent.BoxCollider;
            for (int i = 0; i < _indexedInstances.Count; i++)
            {
                TrafficVehicleAgent other = _indexedInstances[i];
                if (other == null || other == agent || other.BoxCollider == null)
                {
                    continue;
                }

                bool shouldIgnore = isolateFromDrivingPeers &&
                                    other.State.Mode != TrafficAgentMode.DisabledByCollision;
                Physics.IgnoreCollision(agentCol, other.BoxCollider, shouldIgnore);
            }
        }

        /// <summary>
        /// Extrae un agente disponible del pool sin instanciar nuevos GameObjects.
        /// </summary>
        public bool TryAcquire(out TrafficVehicleAgent agent)
        {
            while (_available.Count > 0)
            {
                TrafficVehicleAgent candidate = _available.Pop();
                if (candidate == null)
                {
                    continue;
                }

                _activeInstances.Add(candidate);
                SetDrivingCollisionIsolation(candidate, true);
                agent = candidate;
                return true;
            }

            agent = null;
            return false;
        }

        /// <summary>
        /// Devuelve un agente activo al pool, desactivándolo.
        /// </summary>
        public void Release(TrafficVehicleAgent agent)
        {
            if (agent == null || !_allInstances.Contains(agent))
            {
                return;
            }

            if (!_activeInstances.Remove(agent))
            {
                return;
            }

            agent.DeactivateToPool();
            SetDrivingCollisionIsolation(agent, true);
            _available.Push(agent);
        }

        /// <summary>
        /// Devuelve todos los agentes activos al pool.
        /// </summary>
        public void ReleaseAll()
        {
            if (_activeInstances.Count == 0)
            {
                return;
            }

            foreach (TrafficVehicleAgent agent in _activeInstances)
            {
                if (agent == null) continue;
                agent.DeactivateToPool();
                SetDrivingCollisionIsolation(agent, true);
                _available.Push(agent);
            }

            _activeInstances.Clear();
        }

        private void Clear()
        {
            foreach (TrafficVehicleAgent agent in _allInstances)
            {
                if (agent != null)
                {
                    UnityEngine.Object.DestroyImmediate(agent.gameObject);
                }
            }

            _allInstances.Clear();
            _activeInstances.Clear();
            _indexedInstances.Clear();
            _available.Clear();
            Capacity = 0;
        }
    }
}
