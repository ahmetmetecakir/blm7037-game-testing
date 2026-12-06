using System;
using System.Collections.Generic;
using UnityEngine;

namespace RGame.RoguelikeKit
{
    /// <summary>
    /// Fixed-cell 2D spatial hash grid for zero-allocation nearest-enemy queries.
    /// </summary>
    public sealed class SpatialHashGrid
    {
        private float _cellSize;
        private float _invCellSize;

        private readonly Dictionary<long, List<BaseEnemy>> _cells = new Dictionary<long, List<BaseEnemy>>(256);
        private readonly List<List<BaseEnemy>> _activeCellLists = new List<List<BaseEnemy>>(256);
        private readonly Stack<List<BaseEnemy>> _listPool = new Stack<List<BaseEnemy>>(256);
        private readonly Dictionary<BaseEnemy, long> _enemyCellKeys = new Dictionary<BaseEnemy, long>(256);

        private BaseEnemy[] _topEnemies = new BaseEnemy[16];
        private float[] _topSqrDistances = new float[16];

        public SpatialHashGrid(float cellSize = 3f)
        {
            SetCellSize(cellSize);
        }

        public float CellSize => _cellSize;
        public int Count => _enemyCellKeys.Count;

        public void SetCellSize(float cellSize)
        {
            if (cellSize <= 0.01f)
            {
                throw new ArgumentOutOfRangeException(nameof(cellSize), "Cell size must be greater than 0.01.");
            }

            _cellSize = cellSize;
            _invCellSize = 1f / cellSize;
        }

        public void Clear()
        {
            for (int i = 0; i < _activeCellLists.Count; i++)
            {
                List<BaseEnemy> cellList = _activeCellLists[i];
                cellList.Clear();
                _listPool.Push(cellList);
            }

            _activeCellLists.Clear();
            _cells.Clear();
            _enemyCellKeys.Clear();
        }

        public void Insert(BaseEnemy enemy)
        {
            if (enemy == null)
            {
                return;
            }

            Vector3 pos = enemy.transform.position;
            long newKey = PackCellKey(
                Mathf.FloorToInt(pos.x * _invCellSize),
                Mathf.FloorToInt(pos.y * _invCellSize));

            if (_enemyCellKeys.TryGetValue(enemy, out long oldKey))
            {
                if (oldKey == newKey)
                {
                    return;
                }

                RemoveFromCell(enemy, oldKey);
            }

            if (!_cells.TryGetValue(newKey, out List<BaseEnemy> cellList))
            {
                cellList = _listPool.Count > 0 ? _listPool.Pop() : new List<BaseEnemy>(8);
                _cells[newKey] = cellList;
                _activeCellLists.Add(cellList);
            }

            cellList.Add(enemy);
            _enemyCellKeys[enemy] = newKey;
        }

        public bool Remove(BaseEnemy enemy)
        {
            if (enemy == null || !_enemyCellKeys.TryGetValue(enemy, out long cellKey))
            {
                return false;
            }

            _enemyCellKeys.Remove(enemy);
            RemoveFromCell(enemy, cellKey);
            return true;
        }

        public void Rebuild(IReadOnlyList<BaseEnemy> enemies)
        {
            Clear();

            if (enemies == null)
            {
                return;
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                BaseEnemy enemy = enemies[i];
                if (enemy == null || _enemyCellKeys.ContainsKey(enemy))
                {
                    continue;
                }

                Insert(enemy);
            }
        }

        public int QueryNearestNonAlloc(Vector3 position, float halfWidth, float halfHeight, int maxResults, List<BaseEnemy> resultBuffer)
        {
            if (resultBuffer == null)
            {
                throw new ArgumentNullException(nameof(resultBuffer));
            }

            resultBuffer.Clear();

            if (maxResults <= 0 || _cells.Count == 0 || halfWidth <= 0f || halfHeight <= 0f)
            {
                return 0;
            }

            EnsureTopBuffers(maxResults);

            const float boundaryEpsilon = 1e-4f;
            int minCx = Mathf.FloorToInt((position.x - halfWidth - boundaryEpsilon) * _invCellSize);
            int maxCx = Mathf.FloorToInt((position.x + halfWidth + boundaryEpsilon) * _invCellSize);
            int minCy = Mathf.FloorToInt((position.y - halfHeight - boundaryEpsilon) * _invCellSize);
            int maxCy = Mathf.FloorToInt((position.y + halfHeight + boundaryEpsilon) * _invCellSize);

            int found = 0;

            for (int cx = minCx; cx <= maxCx; cx++)
            {
                for (int cy = minCy; cy <= maxCy; cy++)
                {
                    if (!_cells.TryGetValue(PackCellKey(cx, cy), out List<BaseEnemy> cellEnemies))
                    {
                        continue;
                    }

                    int cellCount = cellEnemies.Count;
                    for (int i = 0; i < cellCount; i++)
                    {
                        BaseEnemy enemy = cellEnemies[i];
                        if (enemy == null)
                        {
                            continue;
                        }

                        Vector3 enemyPos = enemy.transform.position;
                        float dx = enemyPos.x - position.x;
                        float dy = enemyPos.y - position.y;

                        if (Mathf.Abs(dx) >= halfWidth || Mathf.Abs(dy) >= halfHeight)
                        {
                            continue;
                        }

                        float dz = enemyPos.z - position.z;
                        float sqrDist = dx * dx + dy * dy + dz * dz;

                        if (found == maxResults && sqrDist >= _topSqrDistances[maxResults - 1])
                        {
                            continue;
                        }

                        int insertAt = found < maxResults ? found : maxResults - 1;
                        while (insertAt > 0 && sqrDist < _topSqrDistances[insertAt - 1])
                        {
                            if (insertAt < maxResults)
                            {
                                _topSqrDistances[insertAt] = _topSqrDistances[insertAt - 1];
                                _topEnemies[insertAt] = _topEnemies[insertAt - 1];
                            }

                            insertAt--;
                        }

                        _topSqrDistances[insertAt] = sqrDist;
                        _topEnemies[insertAt] = enemy;

                        if (found < maxResults)
                        {
                            found++;
                        }
                    }
                }
            }

            for (int i = 0; i < found; i++)
            {
                resultBuffer.Add(_topEnemies[i]);
                _topEnemies[i] = null;
            }

            return found;
        }

        private void RemoveFromCell(BaseEnemy enemy, long cellKey)
        {
            if (!_cells.TryGetValue(cellKey, out List<BaseEnemy> cellList))
            {
                return;
            }

            int idx = cellList.IndexOf(enemy);
            if (idx >= 0)
            {
                int last = cellList.Count - 1;
                cellList[idx] = cellList[last];
                cellList.RemoveAt(last);
            }
        }

        private void EnsureTopBuffers(int maxResults)
        {
            if (_topEnemies.Length >= maxResults)
            {
                return;
            }

            _topEnemies = new BaseEnemy[maxResults];
            _topSqrDistances = new float[maxResults];
        }

        private static long PackCellKey(int cx, int cy)
        {
            return ((long)cx << 32) | (uint)cy;
        }
    }
}
