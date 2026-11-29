using System;
using System.Collections.Generic;

namespace LineDefense.Core
{
    // 마차는 자원별 칸이 없고 총 적재량만 있음. 무엇을 몇 개 실을지는 경로 상태를 보고 여기서 정함
    public sealed partial class Game
    {
        /// <summary>요새가 자원 1개를 다 쓰는 데 걸리는 시간(초)입니다. 무기는 계속 쏠 때 기준입니다.</summary>
        private float SecondsPerUnit(Node fort, Res resource) =>
            resource == Res.Food ? FortFoodEvery(fort) : FortShotsPerWeapon(fort) * FortCooldown(fort);

        /// <summary>
        /// 요새들에 가져다줄 몫을 한 개씩 정합니다. 매번 가장 먼저 바닥나는 (요새, 자원)에 줍니다.
        /// 요새 보유량과 다른 마차의 예약분은 이미 있는 것으로 칩니다.
        /// </summary>
        /// <param name="available">자원별로 이번에 실을 수 있는 최대량입니다. 인덱스는 (int)Res입니다.</param>
        /// <returns>자원별 몫입니다. 합은 capacity를 넘지 않고, 요새의 빈 칸도 넘지 않습니다.</returns>
        private int[] AllocateToForts(Cart cart, List<Node> forts, int capacity, int[] available)
        {
            var levels = new int[forts.Count, 2];
            for (int i = 0; i < forts.Count; i++)
            {
                foreach (var resource in s_resources)
                {
                    // 이 마차가 해 둔 예약은 지금 싣는 짐으로 채울 몫이라 뺌
                    levels[i, (int)resource] = forts[i].Get(resource) + forts[i].Reserved(resource) - PlanOf(cart, forts[i], resource);
                }
            }

            var share = new int[2];
            for (int unitIndex = 0; unitIndex < capacity; unitIndex++)
            {
                int bestFort = -1;
                Res bestResource = Res.Food;
                float bestSeconds = float.MaxValue;
                for (int i = 0; i < forts.Count; i++)
                {
                    foreach (var resource in s_resources)
                    {
                        int index = (int)resource;
                        if (share[index] >= available[index] || levels[i, index] >= FortCap)
                        {
                            continue;
                        }

                        // 하나 더 받기 전까지 버티는 시간. 0.5를 더해 둘 다 비었으면 빨리 쓰는 쪽이 먼저 받음
                        float seconds = (levels[i, index] + .5f) * SecondsPerUnit(forts[i], resource);
                        if (seconds < bestSeconds)
                        {
                            bestSeconds = seconds;
                            bestFort = i;
                            bestResource = resource;
                        }
                    }
                }

                if (bestFort < 0)
                {
                    break;
                }

                levels[bestFort, (int)bestResource]++;
                share[(int)bestResource]++;
            }

            return share;
        }

        /// <summary>
        /// 창고에 가져다 쌓을 몫을 한 개씩 정합니다. 매번 몫이 덜 찬 자원에 주고, 창고의 자원 몫과 빈 자리는 넘지 않습니다.
        /// 넘겨 싣지 않으므로 마차에 내리지 못할 짐이 남아 자리를 막지 않습니다.
        /// </summary>
        private int[] AllocateToWarehouse(Node warehouse, int capacity, int[] available)
        {
            var share = new int[2];
            var quotas = new[] { WarehouseQuota(warehouse, Res.Food), WarehouseQuota(warehouse, Res.Weapon) };
            int units = Math.Min(capacity, WarehouseFree(warehouse));
            for (int unitIndex = 0; unitIndex < units; unitIndex++)
            {
                int chosen = -1;
                float lowestFill = float.MaxValue;
                foreach (var resource in s_resources)
                {
                    int index = (int)resource, level = warehouse.Get(resource) + share[index];
                    if (share[index] >= available[index] || level >= quotas[index])
                    {
                        continue;
                    }

                    float fill = (level + .5f) / quotas[index];
                    if (fill < lowestFill)
                    {
                        lowestFill = fill;
                        chosen = index;
                    }
                }

                if (chosen < 0)
                {
                    break;
                }

                share[chosen]++;
            }

            return share;
        }

        /// <summary>마차의 진행 방향에서 처음 만나는 창고입니다. 없으면 null입니다.</summary>
        private Node WarehouseAhead(Line line, Cart cart)
        {
            Node warehouse = null;
            Walk(line, cart.PointIndex, cart.Direction, node =>
            {
                if (node.Type != NodeType.Warehouse)
                {
                    return false;
                }

                warehouse = node;
                return true;
            });
            return warehouse;
        }

        /// <summary>
        /// 농장·대장간에서 마차가 자원별로 몇 개까지 들고 갈지 정합니다(이미 실은 것 포함).
        /// 요새 몫을 먼저 정하고, 남는 자리는 여분으로 채웁니다. 두 자원을 모두 내는 노선은 여분을 자원마다 절반까지만 실어
        /// 한 자원이 다른 자원의 자리를 막지 않게 합니다.
        /// </summary>
        private int[] CartTargets(Line line, Cart cart, Node producer)
        {
            int capacity = CartCapacity(cart);
            var available = new[] { cart.Food, cart.Weapon };
            available[(int)ProductOf(producer)] += producer.Stock;
            // 다음 요새나 창고에 닿기 전에 지나는 생산 건물에서 더 실을 수 있음. 가는 동안 1개쯤 더 만들어진다고 봄
            foreach (var node in ProducersAhead(line, cart, producer))
            {
                available[(int)ProductOf(node)] += node.Stock + 1;
            }

            var forts = FortsOnRoute(line, cart);
            if (forts.Count == 0)
            {
                // 다음 창고까지 요새가 없으면 그 창고에 쌓는 것이 목표
                var warehouse = WarehouseAhead(line, cart);
                if (warehouse != null)
                {
                    return AllocateToWarehouse(warehouse, capacity, available);
                }
            }

            var targets = AllocateToForts(cart, forts, capacity, available);

            var lineMakes = new bool[2];
            foreach (int id in line.Nodes)
            {
                var node = NodeById(id);
                if (IsProducer(node))
                {
                    lineMakes[(int)ProductOf(node)] = true;
                }
            }

            int spareLimit = lineMakes[0] && lineMakes[1] ? (capacity + 1) / 2 : capacity;
            for (int spare = capacity - targets[0] - targets[1]; spare > 0; spare--)
            {
                int chosen = -1;
                for (int index = 0; index < 2; index++)
                {
                    if (targets[index] < Math.Min(spareLimit, available[index]) && (chosen < 0 || targets[index] < targets[chosen]))
                    {
                        chosen = index;
                    }
                }

                if (chosen < 0)
                {
                    break;
                }

                targets[chosen]++;
            }

            return targets;
        }

        /// <summary>다음 요새나 창고에 닿기 전에 지나는 다른 생산 건물입니다. 노선 끝에서 되돌아오는 길도 포함합니다.</summary>
        private List<Node> ProducersAhead(Line line, Cart cart, Node producer)
        {
            var ahead = new List<Node>();
            Walk(line, cart.PointIndex, cart.Direction, node =>
            {
                if (node.Type == NodeType.Fort || node.Type == NodeType.Warehouse)
                {
                    return true;
                }

                if (node != producer && IsProducer(node) && !ahead.Contains(node))
                {
                    ahead.Add(node);
                }

                return false;
            });
            return ahead;
        }

        /// <summary>
        /// 이번에 필요한 need개 가운데 지금 생산 건물에서 실을 몫입니다. 같은 자원을 내는 앞쪽 생산 건물까지 합쳐
        /// 재고가 가장 많이 남은 곳부터 한 개씩 맡깁니다(같으면 지금 이곳). 먼저 만나는 곳에서 다 채우면
        /// 끝자락의 생산 건물이 가득 찬 채 생산을 멈추기 때문입니다. 창고나 요새 앞의 마지막 생산 건물은 앞쪽이 없어 필요한 만큼 싣습니다.
        /// </summary>
        private int PickupShare(Line line, Cart cart, Node producer, int need)
        {
            var others = new List<int>();
            foreach (var node in ProducersAhead(line, cart, producer))
            {
                if (ProductOf(node) == ProductOf(producer))
                {
                    others.Add(node.Stock);
                }
            }

            int here = producer.Stock, mine = 0;
            for (int unitIndex = 0; unitIndex < need; unitIndex++)
            {
                int fullest = -1;
                for (int i = 0; i < others.Count; i++)
                {
                    if (others[i] > here && (fullest < 0 || others[i] > others[fullest]))
                    {
                        fullest = i;
                    }
                }

                if (fullest >= 0)
                {
                    others[fullest]--;
                }
                else if (here > 0)
                {
                    here--;
                    mine++;
                }
                else
                {
                    break;
                }
            }

            return mine;
        }

        private static bool IsProducer(Node node)
 => node.Type == NodeType.Farm || node.Type == NodeType.Forge;

        private static Res ProductOf(Node producer) => producer.Type == NodeType.Farm ? Res.Food : Res.Weapon;
    }
}
