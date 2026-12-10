using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CampusBusDriver.Runtime.UI
{
    /// <summary>
    /// Componente uGUI que dibuja la polilínea del GPS sobre el minimapa con grosor constante
    /// y recorte automático dentro de la máscara del contenedor.
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class MinimapGpsLineGraphic : MaskableGraphic
    {
        [SerializeField, Min(1f)] private float _lineWidth = 4.5f;

        private readonly List<Vector2> _points = new List<Vector2>(128);

        public float LineWidth
        {
            get => _lineWidth;
            set
            {
                float clamped = Mathf.Max(1f, value);
                if (!Mathf.Approximately(_lineWidth, clamped))
                {
                    _lineWidth = clamped;
                    SetVerticesDirty();
                }
            }
        }

        public IReadOnlyList<Vector2> Points => _points;

        protected override void Awake()
        {
            base.Awake();
            raycastTarget = false;
        }

        public void SetPoints(IReadOnlyList<Vector2> points)
        {
            _points.Clear();
            if (points != null)
            {
                for (int i = 0; i < points.Count; i++)
                {
                    _points.Add(points[i]);
                }
            }

            SetVerticesDirty();
        }

        public void ClearPoints()
        {
            if (_points.Count == 0)
            {
                return;
            }

            _points.Clear();
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (_points.Count < 2)
            {
                return;
            }

            float halfWidth = Mathf.Max(0.5f, _lineWidth * 0.5f);
            Color32 col = color;
            UIVertex vert = UIVertex.simpleVert;
            vert.color = col;

            Vector2 prevNormal = Vector2.zero;
            bool hasPrev = false;

            for (int i = 0; i < _points.Count - 1; i++)
            {
                Vector2 a = _points[i];
                Vector2 b = _points[i + 1];
                Vector2 delta = b - a;
                float lenSq = delta.sqrMagnitude;
                if (lenSq < 0.01f)
                {
                    continue;
                }

                Vector2 dir = delta / Mathf.Sqrt(lenSq);
                Vector2 normal = new Vector2(-dir.y, dir.x) * halfWidth;

                int baseIdx = vh.currentVertCount;

                vert.position = a - normal;
                vh.AddVert(vert);
                vert.position = a + normal;
                vh.AddVert(vert);
                vert.position = b + normal;
                vh.AddVert(vert);
                vert.position = b - normal;
                vh.AddVert(vert);

                vh.AddTriangle(baseIdx, baseIdx + 1, baseIdx + 2);
                vh.AddTriangle(baseIdx, baseIdx + 2, baseIdx + 3);

                if (hasPrev)
                {
                    // Rellena la cuña exterior en esquinas para evitar huecos en giros cerrados
                    float cross = prevNormal.x * normal.y - prevNormal.y * normal.x;
                    if (Mathf.Abs(cross) > 0.001f)
                    {
                        int jIdx = vh.currentVertCount;
                        Vector2 outerPrev = cross > 0f ? a - prevNormal : a + prevNormal;
                        Vector2 outerCurr = cross > 0f ? a - normal : a + normal;
                        vert.position = a;
                        vh.AddVert(vert);
                        vert.position = outerPrev;
                        vh.AddVert(vert);
                        vert.position = outerCurr;
                        vh.AddVert(vert);
                        vh.AddTriangle(jIdx, jIdx + 1, jIdx + 2);
                    }
                }

                prevNormal = normal;
                hasPrev = true;
            }
        }
    }
}
