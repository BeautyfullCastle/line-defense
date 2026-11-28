using System;
using System.Collections.Generic;

namespace LineDefense.Core
{
    // 창고는 자원별 칸이 없고 총 보관량만 있음. 자원마다 얼마까지 받을지는 연결 상태를 보고 여기서 정함
    public sealed partial class Game
    {
        // 두 자원이 모두 들어올 수 있으면 자원마다 이 비율은 남겨 둬, 먼저 온 자원이 창고를 다 차지하지 않게 함
        private const int MinShareDivisor = 3;

        /// <summary>
        /// 창고가 지금 이 자원을 몇 개까지 받을지입니다. 두 자원의 몫을 더하면 총 보관량입니다.
        /// 한 자원만 들어올 수 있으면 전부 그 몫이고, 둘 다 들어오면 연결된 요새의 부족분에 비례해 나눕니다.
        /// 몫이 줄어도 이미 보관한 것은 그대로 둡니다.
        /// </summary>
        public int WarehouseQuota(Node warehouse, Res resource) => WarehouseQuota(warehouse, resource, WarehouseForts(warehouse));

        private int WarehouseQuota(Node warehouse, Res resource, List<Node> forts)
        {
            int capacity = WarehouseCapacity(warehouse);
            bool food = CanReceive(warehouse, Res.Food), weapon = CanReceive(warehouse, Res.Weapon);
            if (food != weapon)
            {
                return (resource == Res.Food) == food ? capacity : 0;
            }

            // 1을 더해 부족분이 없을 때는 반씩 나눔
            float foodNeed = 1f, weaponNeed = 1f;
            foreach (var fort in forts)
            {
                foodNeed += NeedOf(fort, Res.Food);
                weaponNeed += NeedOf(fort, Res.Weapon);
            }

            int minimum = capacity / MinShareDivisor;
            int foodQuota = Math.Clamp(RoundToInt(capacity * foodNeed / (foodNeed + weaponNeed)), minimum, capacity - minimum);
            return resource == Res.Food ? foodQuota : capacity - foodQuota;
        }

        // 이미 보관 중이거나, 이어진 노선의 생산 건물 또는 그 노선으로 이어진 다른 창고에서 들어올 수 있는지
        private bool CanReceive(Node warehouse, Res resource)
        {
            if (warehouse.Get(resource) > 0)
            {
                return true;
            }

            foreach (var line in LinesWith(warehouse.Id))
            {
                foreach (int id in line.Nodes)
                {
                    var node = NodeById(id);
                    if (IsProducer(node) && ProductOf(node) == resource)
                    {
                        return true;
                    }

                    if (node.Type == NodeType.Warehouse && node != warehouse && HasSupplyFor(node, resource))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // 다른 창고 한 단계까지만 봄: 그 창고가 보관 중이거나 이어진 생산 건물이 있는지
        private bool HasSupplyFor(Node warehouse, Res resource)
        {
            if (warehouse.Get(resource) > 0)
            {
                return true;
            }

            foreach (var line in LinesWith(warehouse.Id))
            {
                foreach (int id in line.Nodes)
                {
                    var node = NodeById(id);
                    if (IsProducer(node) && ProductOf(node) == resource)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>창고에서 더 비어 있는 자리 수입니다.</summary>
        private int WarehouseFree(Node warehouse) => Math.Max(0, WarehouseCapacity(warehouse) - warehouse.Food - warehouse.Weapon);
    }
}
