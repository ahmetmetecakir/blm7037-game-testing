using System;
using System.Collections.Generic;
using RGame.Framework;
using UnityEngine;

namespace RGame.RoguelikeKit
{
    public class EnemySystem : DescriptionBaseSO
    {
        private const int DefaultMaxNearestEnemies = 10;

        [NonSerialized] public bool UseSpatialGrid = false;
        [NonSerialized] public float SpatialGridCellSize = 3f;

        private readonly List<BaseEnemy> _activeEnemies = new List<BaseEnemy>();
        private readonly List<BaseEnemy> _queryBuffer = new List<BaseEnemy>(16);
        private SpatialHashGrid _spatialGrid;

        public int ActiveEnemyCount => _activeEnemies.Count;

        private void OnEnable()
        {
            _activeEnemies.Clear();
            _spatialGrid?.Clear();
        }

        public void AddEnemy(BaseEnemy meleeEnemy)
        {
            _activeEnemies.Add(meleeEnemy);
            if (UseSpatialGrid && meleeEnemy != null)
            {
                EnsureSpatialGrid().Insert(meleeEnemy);
            }
        }

        public void RemoveEnemy(BaseEnemy meleeEnemy)
        {
            _activeEnemies.Remove(meleeEnemy);
            _spatialGrid?.Remove(meleeEnemy);
        }

        public List<BaseEnemy> GetEnemies()
        {
            List<BaseEnemy> enemies = new List<BaseEnemy>(_activeEnemies);

            return enemies;
        }

        public void ClearEnemies()
        {
            _activeEnemies.Clear();
            _spatialGrid?.Clear();
        }

        public void SyncSpatialGrid()
        {
            EnsureSpatialGrid().Rebuild(_activeEnemies);
        }

        public List<BaseEnemy> GetNearestEnemies(Vector3 position, float x, float y)
        {
            if (UseSpatialGrid)
            {
                if (_activeEnemies.Count == 0)
                {
                    return new List<BaseEnemy>();
                }

                if (_spatialGrid == null || (_spatialGrid.Count == 0 && _activeEnemies.Count > 0))
                {
                    SyncSpatialGrid();
                }

                _spatialGrid.QueryNearestNonAlloc(position, x, y, DefaultMaxNearestEnemies, _queryBuffer);
                return new List<BaseEnemy>(_queryBuffer);
            }

            return GetNearestEnemiesLinear(position, x, y, DefaultMaxNearestEnemies);
        }

        public int GetNearestEnemiesNonAlloc(Vector3 position, float x, float y, List<BaseEnemy> results, int maxResults = DefaultMaxNearestEnemies)
        {
            if (results == null)
            {
                throw new ArgumentNullException(nameof(results));
            }

            results.Clear();

            if (_activeEnemies.Count == 0 || maxResults <= 0)
            {
                return 0;
            }

            if (UseSpatialGrid)
            {
                if (_spatialGrid == null || (_spatialGrid.Count == 0 && _activeEnemies.Count > 0))
                {
                    SyncSpatialGrid();
                }

                return _spatialGrid.QueryNearestNonAlloc(position, x, y, maxResults, results);
            }

            return PopulateNearestEnemiesLinear(position, x, y, maxResults, results);
        }

        private List<BaseEnemy> GetNearestEnemiesLinear(Vector3 position, float x, float y, int maxResults)
        {
            List<BaseEnemy> nearestEnemies = new List<BaseEnemy>();
            PopulateNearestEnemiesLinear(position, x, y, maxResults, nearestEnemies);
            return nearestEnemies;
        }

        private int PopulateNearestEnemiesLinear(Vector3 position, float x, float y, int maxResults, List<BaseEnemy> results)
        {
            if (_activeEnemies.Count == 0 || maxResults <= 0)
            {
                return 0;
            }

            List<(BaseEnemy enemy, float distance)> enemyDistances = new List<(BaseEnemy, float)>();

            foreach (var enemy in _activeEnemies)
            {
                if (enemy == null) continue;

                float distance = Vector3.Distance(position, enemy.transform.position);
                if (Mathf.Abs(position.x - enemy.transform.position.x) < x &&
                    Mathf.Abs(position.y - enemy.transform.position.y) < y)
                {
                    enemyDistances.Add((enemy, distance));
                }
            }

            enemyDistances.Sort((a, b) => a.distance.CompareTo(b.distance));

            int count = Mathf.Min(maxResults, enemyDistances.Count);
            for (int i = 0; i < count; i++)
            {
                results.Add(enemyDistances[i].enemy);
            }

            return count;
        }

        private SpatialHashGrid EnsureSpatialGrid()
        {
            if (_spatialGrid == null)
            {
                _spatialGrid = new SpatialHashGrid(SpatialGridCellSize);
            }
            else if (!Mathf.Approximately(_spatialGrid.CellSize, SpatialGridCellSize))
            {
                _spatialGrid.SetCellSize(SpatialGridCellSize);
            }

            return _spatialGrid;
        }
    }
}
