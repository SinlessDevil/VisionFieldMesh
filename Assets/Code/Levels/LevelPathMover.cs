using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Code.Levels
{
    [ExecuteAlways]
    public class LevelPathMover : MonoBehaviour
    {
        [SerializeField] private List<Vector3> _points = new();

        [Space(10), Header("Gizmos Settings")]
        [SerializeField] private Color _lineColor = Color.green;
        [SerializeField] private Color _pointColor = Color.red;
        [SerializeField] private float _pointSize = 0.2f;

        [Space(10), Header("Path Settings")]
        [SerializeField] private bool _loopPath = false;

        public List<Vector3> Points => _points;
        public bool LoopPath => _loopPath;

        public Vector3[] GetWorldPoints()
        {
            Vector3[] worldPoints = new Vector3[_points.Count];
            for (int i = 0; i < _points.Count; i++)
                worldPoints[i] = transform.TransformPoint(_points[i]);

            return worldPoints;
        }

        private void Reset()
        {
            _points = new List<Vector3>
            {
                new(-1, 0, -1),
                new(1, 0, -1),
                new(0, 0, 1)
            };
        }

        private void OnDrawGizmos()
        {
            if (_points == null || _points.Count < 2)
                return;

            Gizmos.color = _lineColor;
            int count = _loopPath ? _points.Count : _points.Count - 1;
            for (int i = 0; i < count; i++)
            {
                Vector3 worldPos = transform.TransformPoint(_points[i]);
                Vector3 next = transform.TransformPoint(_points[(i + 1) % _points.Count]);
                Gizmos.DrawLine(worldPos, next);
            }

            Gizmos.color = _pointColor;
            foreach (var point in _points)
            {
                Gizmos.DrawSphere(transform.TransformPoint(point), _pointSize);
            }
        }

#if UNITY_EDITOR
        [Button("Add Point")]
        private void AddPoint()
        {
            Undo.RecordObject(this, "Add Point");
            Vector3 newPoint = _points.Count > 0 ? _points[^1] + Vector3.right : Vector3.zero;
            _points.Add(newPoint);
            EditorUtility.SetDirty(this);
        }
#endif
    }
}