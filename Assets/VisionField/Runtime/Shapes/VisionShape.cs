using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting.APIUpdating;

namespace SinlessDevil.Vision.Shapes
{
    /// <summary>
    /// The single description of a vision field's shape, shared by the mesh, the detector and (later) the GPU.
    /// Coordinates are the cone's local XZ plane: <c>x</c> is right and <c>y</c> holds the local Z (forward).
    /// The field is a fan from <see cref="FanCenter"/> to the outline points.
    /// </summary>
    [Serializable]
    public abstract class VisionShape
    {
        [SerializeField, Min(3)] private int _segments = 64;

        /// <summary>Number of outline intervals used by the mesh and polygon tests, rounded up so every corner is sampled.</summary>
        public int Segments
        {
            get => Mathf.CeilToInt(Mathf.Max(3, _segments) / (float)SegmentMultiple) * SegmentMultiple;
            set => _segments = value;
        }

        /// <summary>Polygonal outlines need a multiple of their edge count so corners land on samples.</summary>
        protected virtual int SegmentMultiple => 1;

        /// <summary>The fan's centre: where the mesh fan and line-of-sight rays start.</summary>
        public virtual Vector2 FanCenter => Vector2.zero;

        /// <summary>True when the outline loops back to its start (circle, rectangle); false for an open edge.</summary>
        public abstract bool IsClosedLoop { get; }

        /// <summary>Distance from the cone's origin to the farthest point of the shape.</summary>
        public abstract float ReachRadius { get; }

        /// <summary>Number of outline points: closed loops don't repeat their first point.</summary>
        public int OutlinePointCount => IsClosedLoop ? Segments : Segments + 1;

        public abstract bool Contains(Vector2 point);

        /// <summary>A point on the outline for <paramref name="t"/> in [0, 1].</summary>
        public abstract Vector2 GetOutlinePoint(float t);

        public Vector2 GetOutlinePoint(int index) => GetOutlinePoint(index / (float)Segments);

        public void GetOutline(List<Vector2> points)
        {
            points.Clear();
            for (int i = 0; i < OutlinePointCount; i++)
                points.Add(GetOutlinePoint(i));
        }

        /// <summary>Changes whenever a parameter that affects the geometry changes.</summary>
        public int GetGeometryHash() => HashCode.Combine(GetType(), Segments, GetParameterHash());

        protected abstract int GetParameterHash();
    }

    [Serializable]
    [MovedFrom(true, sourceNamespace: "Code.VisionCone.Shapes", sourceAssembly: "Game")]
    public sealed class CircleShape : VisionShape
    {
        [SerializeField, Min(0.01f)] private float _range = 6f;
        [SerializeField, Range(1f, 360f)] private float _angle = 360f;

        public float Range { get => _range; set => _range = value; }
        public float Angle { get => _angle; set => _angle = value; }

        public override bool IsClosedLoop => _angle >= 360f;
        public override float ReachRadius => _range;

        public override bool Contains(Vector2 point) => VisionShapeMath.InSector(point, _range, _angle);

        public override Vector2 GetOutlinePoint(float t)
        {
            float angle = Mathf.Min(_angle, 360f);
            float radians = (-angle * 0.5f + t * angle + 90f) * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians)) * _range;
        }

        protected override int GetParameterHash() => HashCode.Combine(_range, _angle);
    }

    [Serializable]
    [MovedFrom(true, sourceNamespace: "Code.VisionCone.Shapes", sourceAssembly: "Game")]
    public sealed class RectangleShape : VisionShape
    {
        [SerializeField, Min(0.01f)] private float _width = 15f;
        [SerializeField, Min(0.01f)] private float _height = 15f;

        public float Width { get => _width; set => _width = value; }
        public float Height { get => _height; set => _height = value; }

        protected override int SegmentMultiple => 4;

        public override bool IsClosedLoop => true;
        public override float ReachRadius => new Vector2(_width, _height).magnitude * 0.5f;

        public override bool Contains(Vector2 point) => VisionShapeMath.InRectangle(point, _width, _height);

        public override Vector2 GetOutlinePoint(float t)
        {
            float halfW = _width * 0.5f;
            float halfH = _height * 0.5f;
            float side = t * 4f;

            return side switch
            {
                < 1f => new Vector2(Mathf.Lerp(-halfW, halfW, side), -halfH),
                < 2f => new Vector2(halfW, Mathf.Lerp(-halfH, halfH, side - 1f)),
                < 3f => new Vector2(Mathf.Lerp(halfW, -halfW, side - 2f), halfH),
                _ => new Vector2(-halfW, Mathf.Lerp(halfH, -halfH, side - 3f)),
            };
        }

        protected override int GetParameterHash() => HashCode.Combine(_width, _height);
    }

    [Serializable]
    [MovedFrom(true, sourceNamespace: "Code.VisionCone.Shapes", sourceAssembly: "Game")]
    public sealed class RhombusShape : VisionShape
    {
        [SerializeField, Min(0.01f)] private float _sideLength = 12f;
        [SerializeField, Range(10f, 170f)] private float _angleDegrees = 120f;

        public float SideLength { get => _sideLength; set => _sideLength = value; }
        public float AngleDegrees { get => _angleDegrees; set => _angleDegrees = value; }

        private Vector2 HalfDiagonals => VisionShapeMath.RhombusHalfDiagonals(_sideLength, _angleDegrees);

        protected override int SegmentMultiple => 4;

        public override bool IsClosedLoop => true;
        public override float ReachRadius => Mathf.Max(HalfDiagonals.x, HalfDiagonals.y);

        public override bool Contains(Vector2 point)
        {
            Vector2 half = HalfDiagonals;
            return VisionShapeMath.InRhombus(point, half.x, half.y);
        }

        public override Vector2 GetOutlinePoint(float t)
        {
            Vector2 half = HalfDiagonals;
            float side = t * 4f;

            return side switch
            {
                < 1f => Vector2.Lerp(new Vector2(0f, -half.y), new Vector2(half.x, 0f), side),
                < 2f => Vector2.Lerp(new Vector2(half.x, 0f), new Vector2(0f, half.y), side - 1f),
                < 3f => Vector2.Lerp(new Vector2(0f, half.y), new Vector2(-half.x, 0f), side - 2f),
                _ => Vector2.Lerp(new Vector2(-half.x, 0f), new Vector2(0f, -half.y), side - 3f),
            };
        }

        protected override int GetParameterHash() => HashCode.Combine(_sideLength, _angleDegrees);
    }

    /// <summary>A triangle with its base through the origin and its apex ahead, rotated by the tilt.</summary>
    [Serializable]
    [MovedFrom(true, sourceNamespace: "Code.VisionCone.Shapes", sourceAssembly: "Game")]
    public sealed class ArrowShape : VisionShape
    {
        [SerializeField, Min(0.01f)] private float _width = 12f;
        [SerializeField, Min(0.01f)] private float _height = 20f;
        [SerializeField, Range(-45f, 45f)] private float _tiltAngle;

        public float Width { get => _width; set => _width = value; }
        public float Height { get => _height; set => _height = value; }
        public float TiltAngle { get => _tiltAngle; set => _tiltAngle = value; }

        private Vector2 Left => new(-_width * 0.5f, 0f);
        private Vector2 Right => new(_width * 0.5f, 0f);
        private Vector2 Apex => new(0f, _height * 0.5f);

        protected override int SegmentMultiple => 3;

        public override bool IsClosedLoop => true;
        public override float ReachRadius => Mathf.Max(_width, _height) * 0.5f;

        public override bool Contains(Vector2 point) =>
            VisionShapeMath.InTriangle(VisionShapeMath.RotateY(point, -_tiltAngle), Left, Right, Apex);

        public override Vector2 GetOutlinePoint(float t)
        {
            float side = t * 3f;
            Vector2 point = side switch
            {
                < 1f => Vector2.Lerp(Left, Right, side),
                < 2f => Vector2.Lerp(Right, Apex, side - 1f),
                _ => Vector2.Lerp(Apex, Left, side - 2f),
            };

            return VisionShapeMath.RotateY(point, _tiltAngle);
        }

        protected override int GetParameterHash() => HashCode.Combine(_width, _height, _tiltAngle);
    }

    /// <summary>A fan from an offset centre to a straight far edge at <c>z = height</c>.</summary>
    [Serializable]
    [MovedFrom(true, sourceNamespace: "Code.VisionCone.Shapes", sourceAssembly: "Game")]
    public sealed class OffsetTriangleShape : VisionShape
    {
        [SerializeField, Min(0.01f)] private float _width = 10f;
        [SerializeField, Min(0.01f)] private float _height = 10f;
        [SerializeField] private Vector2 _centerOffset;

        public float Width { get => _width; set => _width = value; }
        public float Height { get => _height; set => _height = value; }
        public Vector2 CenterOffset { get => _centerOffset; set => _centerOffset = value; }

        public override Vector2 FanCenter => _centerOffset;
        public override bool IsClosedLoop => false;
        public override float ReachRadius => Mathf.Max(_centerOffset.magnitude, new Vector2(_width * 0.5f, _height).magnitude);

        public override bool Contains(Vector2 point) =>
            VisionShapeMath.InTriangle(point, _centerOffset, new Vector2(-_width * 0.5f, _height), new Vector2(_width * 0.5f, _height));

        public override Vector2 GetOutlinePoint(float t) => new(Mathf.Lerp(-_width * 0.5f, _width * 0.5f, t), _height);

        protected override int GetParameterHash() => HashCode.Combine(_width, _height, _centerOffset);
    }

    /// <summary>A fan from an offset centre to a curved far edge.</summary>
    [Serializable]
    [MovedFrom(true, sourceNamespace: "Code.VisionCone.Shapes", sourceAssembly: "Game")]
    public sealed class HalfEllipseShape : VisionShape
    {
        [SerializeField, Min(0.01f)] private float _width = 12f;
        [SerializeField, Min(0f)] private float _height = 5f;
        [SerializeField, Min(0f)] private float _preLength = 10f;
        [SerializeField, Min(0f)] private float _length = 2f;
        [SerializeField] private Vector2 _centerOffset;

        [NonSerialized] private List<Vector2> _fanPolygon;
        [NonSerialized] private int _fanPolygonHash;
        [NonSerialized] private float _reachRadius;

        public float Width { get => _width; set => _width = value; }
        public float Height { get => _height; set => _height = value; }
        public float PreLength { get => _preLength; set => _preLength = value; }
        public float Length { get => _length; set => _length = value; }
        public Vector2 CenterOffset { get => _centerOffset; set => _centerOffset = value; }

        public override Vector2 FanCenter => _centerOffset;
        public override bool IsClosedLoop => false;

        public override float ReachRadius
        {
            get
            {
                RebuildFanIfChanged();
                return _reachRadius;
            }
        }

        // The fan is star-shaped but not convex, so it is tested as a polygon (centre + outline), cached per geometry.
        public override bool Contains(Vector2 point)
        {
            RebuildFanIfChanged();
            return VisionShapeMath.InPolygon(point, _fanPolygon);
        }

        private void RebuildFanIfChanged()
        {
            _fanPolygon ??= new List<Vector2>();
            int hash = GetGeometryHash();
            if (hash == _fanPolygonHash && _fanPolygon.Count > 0)
                return;

            GetOutline(_fanPolygon);
            _reachRadius = _centerOffset.magnitude;
            foreach (Vector2 point in _fanPolygon)
                _reachRadius = Mathf.Max(_reachRadius, point.magnitude);

            _fanPolygon.Insert(0, _centerOffset);
            _fanPolygonHash = hash;
        }

        public override Vector2 GetOutlinePoint(float t) =>
            VisionShapeMath.HalfEllipseEdge(t, _width, _height, _preLength, _length);

        protected override int GetParameterHash() => HashCode.Combine(_width, _height, _preLength, _length, _centerOffset);
    }
}
