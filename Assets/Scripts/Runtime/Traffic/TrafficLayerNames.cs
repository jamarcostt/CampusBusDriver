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

        public static bool TryGetLayer(string layerName, out int layerIndex)
        {
            if (string.IsNullOrEmpty(layerName))
            {
                layerIndex = -1;
                return false;
            }

            layerIndex = LayerMask.NameToLayer(layerName);
            return layerIndex >= 0;
        }

        public static int GetRoadSurfaceMaskOrDefault()
        {
            return TryGetLayer(RoadSurface, out int layer)
                ? (1 << layer)
                : Physics.DefaultRaycastLayers;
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
