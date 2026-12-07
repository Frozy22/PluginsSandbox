using System;
using System.Collections.Generic;
using UnityEngine;

namespace FrozenBox.Domains
{
    /// <summary>
    /// Baked walkable points of a <see cref="DomainSurface"/>: at most one NavMesh point per cell of a horizontal grid
    /// over the domain, with its NavMesh area. Stored packed (9 bytes a point) to keep the asset small.
    /// </summary>
    public sealed class DomainSurfaceData : ScriptableObject, ISerializationCallbackReceiver
    {
        private const int BytesPerPoint = 9;

        [SerializeField] private Vector3 _origin;
        [SerializeField] private float _cellSize = 1f;
        [SerializeField] private int _sizeX;
        [SerializeField] private int _sizeZ;
        [SerializeField] private float _minY;
        [SerializeField] private float _maxY;
        [SerializeField] private int _agentTypeId;
        [SerializeField] private int _areaMask;
        [SerializeField] private int _domainHash;
        [SerializeField, HideInInspector] private byte[] _packed = Array.Empty<byte>();

        [NonSerialized] private Vector3[]? _points;
        [NonSerialized] private int[]? _cells;
        [NonSerialized] private byte[]? _areas;

        /// <summary>World position of the grid corner with the smallest X and Z.</summary>
        public Vector3 Origin => _origin;

        public float CellSize => _cellSize;
        public int SizeX => _sizeX;
        public int SizeZ => _sizeZ;
        public int AgentTypeId => _agentTypeId;

        /// <summary>NavMesh areas the bake accepted.</summary>
        public int AreaMask => _areaMask;

        /// <summary><see cref="DomainOctree.ComputeSourceHash"/> of the domain colliders at bake time.</summary>
        public int DomainHash => _domainHash;

        public int PointCount => _packed.Length / BytesPerPoint;

        public Vector3 GetPoint(int index)
        {
            Unpack();
            return _points![index];
        }

        public int GetCell(int index)
        {
            Unpack();
            return _cells![index];
        }

        /// <summary>NavMesh area index of the point (0..31).</summary>
        public int GetArea(int index)
        {
            Unpack();
            return _areas![index];
        }

        /// <summary>Grid cell under <paramref name="position"/>, or -1 outside the grid.</summary>
        public int CellAt(Vector3 position)
        {
            var x = Mathf.FloorToInt((position.x - _origin.x) / _cellSize);
            var z = Mathf.FloorToInt((position.z - _origin.z) / _cellSize);
            if (x < 0 || z < 0 || x >= _sizeX || z >= _sizeZ) return -1;
            return z * _sizeX + x;
        }

        public Vector3 CellCenter(int cell)
            => _origin + new Vector3((cell % _sizeX + 0.5f) * _cellSize, 0f, (cell / _sizeX + 0.5f) * _cellSize);

        internal void Write(Vector3 origin, float cellSize, int sizeX, int sizeZ, int agentTypeId, int areaMask,
            int domainHash, IReadOnlyList<(int Cell, Vector3 Position, int Area)> points)
        {
            _origin = origin;
            _cellSize = cellSize;
            _sizeX = sizeX;
            _sizeZ = sizeZ;
            _agentTypeId = agentTypeId;
            _areaMask = areaMask;
            _domainHash = domainHash;

            _minY = float.PositiveInfinity;
            _maxY = float.NegativeInfinity;
            foreach (var point in points)
            {
                _minY = Mathf.Min(_minY, point.Position.y);
                _maxY = Mathf.Max(_maxY, point.Position.y);
            }

            if (points.Count == 0) _minY = _maxY = origin.y;

            _packed = new byte[points.Count * BytesPerPoint];
            var heightRange = Mathf.Max(_maxY - _minY, 1e-4f);
            for (var i = 0; i < points.Count; i++)
            {
                var (cell, position, area) = points[i];
                var offset = i * BytesPerPoint;
                var corner = CellCenter(cell) - new Vector3(cellSize * 0.5f, 0f, cellSize * 0.5f);
                BitConverter.TryWriteBytes(new Span<byte>(_packed, offset, 4), cell);
                var height = (ushort)Mathf.RoundToInt(Mathf.Clamp01((position.y - _minY) / heightRange) * ushort.MaxValue);
                BitConverter.TryWriteBytes(new Span<byte>(_packed, offset + 4, 2), height);
                _packed[offset + 6] = Quantize((position.x - corner.x) / cellSize);
                _packed[offset + 7] = Quantize((position.z - corner.z) / cellSize);
                _packed[offset + 8] = (byte)area;
            }

            _points = null;
            _cells = null;
            _areas = null;
        }

        void ISerializationCallbackReceiver.OnBeforeSerialize()
        {
        }

        // A reimport or undo replaces the packed bytes in place: drop the unpacked cache.
        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            _points = null;
            _cells = null;
            _areas = null;
        }

        private static byte Quantize(float normalized) => (byte)Mathf.RoundToInt(Mathf.Clamp01(normalized) * 255f);

        private void Unpack()
        {
            if (_points != null) return;
            var count = PointCount;
            var points = new Vector3[count];
            var cells = new int[count];
            var areas = new byte[count];
            var heightRange = Mathf.Max(_maxY - _minY, 1e-4f);
            for (var i = 0; i < count; i++)
            {
                var offset = i * BytesPerPoint;
                var cell = BitConverter.ToInt32(_packed, offset);
                var height = BitConverter.ToUInt16(_packed, offset + 4);
                var corner = CellCenter(cell) - new Vector3(_cellSize * 0.5f, 0f, _cellSize * 0.5f);
                cells[i] = cell;
                points[i] = new Vector3(corner.x + _packed[offset + 6] / 255f * _cellSize,
                    _minY + height / (float)ushort.MaxValue * heightRange,
                    corner.z + _packed[offset + 7] / 255f * _cellSize);
                areas[i] = _packed[offset + 8];
            }

            _cells = cells;
            _areas = areas;
            _points = points;
        }
    }
}
