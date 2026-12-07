using System;
using System.Collections.Generic;
using FrozenBox.Utils;
using UnityEngine;
using UnityEngine.AI;

namespace FrozenBox.Inspector
{
    [Serializable]
    public struct SerializableNavMeshFilter
    {
        [NavMeshAreaMask] public int AreaMask;
        [NavMeshAgentId] public int AgentTypeId;
        public CostOverride[]? Costs;

        public static implicit operator NavMeshQueryFilter(SerializableNavMeshFilter filter)
        {
            var queryFilter = new NavMeshQueryFilter
            {
                areaMask = filter.AreaMask,
                agentTypeID = filter.AgentTypeId
            };
            if (filter.Costs != null)
            {
                foreach (var costOverride in filter.Costs)
                    queryFilter.SetAreaCost(costOverride.AreaId, costOverride.Cost);
            }

            return queryFilter;
        }

        public static explicit operator SerializableNavMeshFilter(NavMeshQueryFilter filter)
        {
            var queryFilter = new SerializableNavMeshFilter
            {
                AreaMask = filter.areaMask,
                AgentTypeId = filter.agentTypeID
            };

            var costs = new List<CostOverride>();
            for (var i = 0; i < 32; i++)
            {
                var cost = filter.GetAreaCost(i);

                if (!Mathf.Approximately(NavMesh.GetAreaCost(i), cost))
                    costs.Add(new CostOverride { AreaId = i, Cost = cost });
            }

            queryFilter.Costs = costs.IsNotEmpty() ? costs.ToArray() : null;
            return queryFilter;
        }

        [Serializable]
        public struct CostOverride
        {
            [NavMeshAreaId] public int AreaId;
            public float Cost;
        }
    }
}
