using UnityEngine;

namespace CampusBusDriver.Runtime.Traffic
{
    /// <summary>
    /// Constantes y utilidades sin asignaciones en heap para capas físicas y de renderizado de tráfico.
    /// </summary>
    public static class TrafficLayerNames
    {
        public const string RoadSurface = "RoadSurface";
        public const string TrafficDriving = "TrafficDriving";
        public const string TrafficDisabled = "TrafficDisabled";
        public const string Bus = "Bus";
        public const string Pedestrian = "Pedestrian";
        public const string DecorSmall = "DecorSmall";

        private static bool _cacheInitialized;
        private static int _roadSurfaceLayer = -1;
        private static int _trafficDrivingLayer = -1;
        private static int _trafficDisabledLayer = -1;
        private static int _busLayer = -1;
        private static int _pedestrianLayer = -1;
        private static int _decorSmallLayer = -1;
        private static int _roadSurfaceMaskOrDefault = Physics.DefaultRaycastLayers;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache()
        {
            _cacheInitialized = false;
            _roadSurfaceLayer = -1;
            _trafficDrivingLayer = -1;
            _trafficDisabledLayer = -1;
            _busLayer = -1;
            _pedestrianLayer = -1;
            _decorSmallLayer = -1;
            _roadSurfaceMaskOrDefault = Physics.DefaultRaycastLayers;
        }

        private static void EnsureCache()
        {
            if (_cacheInitialized)
            {
                return;
            }

            _roadSurfaceLayer = LayerMask.NameToLayer(RoadSurface);
            _trafficDrivingLayer = LayerMask.NameToLayer(TrafficDriving);
            _trafficDisabledLayer = LayerMask.NameToLayer(TrafficDisabled);
            _busLayer = LayerMask.NameToLayer(Bus);
            _pedestrianLayer = LayerMask.NameToLayer(Pedestrian);
            _decorSmallLayer = LayerMask.NameToLayer(DecorSmall);
            _roadSurfaceMaskOrDefault = _roadSurfaceLayer >= 0
                ? (1 << _roadSurfaceLayer)
                : Physics.DefaultRaycastLayers;
            _cacheInitialized = true;
        }

        public static bool TryGetLayer(string layerName, out int layerIndex)
        {
            if (string.IsNullOrEmpty(layerName))
            {
                layerIndex = -1;
                return false;
            }

            EnsureCache();

            switch (layerName)
            {
                case RoadSurface:
                    layerIndex = _roadSurfaceLayer;
                    return layerIndex >= 0;
                case TrafficDriving:
                    layerIndex = _trafficDrivingLayer;
                    return layerIndex >= 0;
                case TrafficDisabled:
                    layerIndex = _trafficDisabledLayer;
                    return layerIndex >= 0;
                case Bus:
                    layerIndex = _busLayer;
                    return layerIndex >= 0;
                case Pedestrian:
                    layerIndex = _pedestrianLayer;
                    return layerIndex >= 0;
                case DecorSmall:
                    layerIndex = _decorSmallLayer;
                    return layerIndex >= 0;
                default:
                    layerIndex = LayerMask.NameToLayer(layerName);
                    return layerIndex >= 0;
            }
        }

        public static int GetRoadSurfaceMaskOrDefault()
        {
            EnsureCache();
            return _roadSurfaceMaskOrDefault;
        }

        public static void SetLayerRecursively(GameObject root, int layerIndex)
        {
            if (root == null || layerIndex < 0 || layerIndex > 31)
            {
                return;
            }

            SetLayerRecursively(root.transform, layerIndex);
        }

        private static void SetLayerRecursively(Transform current, int layerIndex)
        {
            current.gameObject.layer = layerIndex;
            int childCount = current.childCount;
            for (int i = 0; i < childCount; i++)
            {
                SetLayerRecursively(current.GetChild(i), layerIndex);
            }
        }
    }
}
