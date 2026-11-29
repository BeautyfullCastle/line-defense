using System;
using System.Collections.Generic;

namespace LineDefense.Core
{
    // 마차의 예약, 창고, 요새 인도 로직
    public sealed partial class Game
    {
        private static readonly Res[] s_resources = { Res.Food, Res.Weapon };

        private int FortCap => RoundToInt(Balance.FORT_CAP);

        /// <summary>요새가 더 받을 수 있는 실수요입니다. 예약분은 뺍니다.</summary>
        private int NeedOf(Node fort, Res resource) => Math.Max(0, FortCap - fort.Get(resource) - fort.Reserved(resource));

        private int CartRoom(Cart cart) => Math.Max(0, CartCapacity(cart) - cart.Food - cart.Weapon);

        private int PlanOf(Cart cart, Node fort, Res resource) =>
            cart.Plan != null && cart.Plan.TryGetValue(fort.Id, out var planAmounts) ? planAmounts[(int)resource] : 0;

        private void AddPlan(Cart cart, Node fort, Res resource, int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            if (cart.Plan == null)
            {
                cart.Plan = new Dictionary<int, int[]>();
            }

            if (!cart.Plan.TryGetValue(fort.Id, out var planAmounts))
            {
                cart.Plan[fort.Id] = planAmounts = new int[2];
            }

            planAmounts[(int)resource] += amount;
            fort.AddReserved(resource, amount);
        }

        /// <summary>fid가 -1이면 이 마차의 예약을 모두 풀고, 아니면 그 요새 예약만 풉니다.</summary>
        private void ReleasePlan(Cart cart, int fortId)
        {
            if (cart.Plan == null || cart.Plan.Count == 0)
            {
                return;
            }

            var fortIds = fortId >= 0 ? new List<int> { fortId } : new List<int>(cart.Plan.Keys);
            foreach (int id in fortIds)
            {
                if (!cart.Plan.TryGetValue(id, out var planAmounts))
                {
                    continue;
                }

                var fort = NodeById(id);
                if (fort != null)
                {
                    foreach (var resource in s_resources)
                    {
                        fort.AddReserved(resource, -Math.Min(fort.Reserved(resource), planAmounts[(int)resource]));
                    }
                }

                cart.Plan.Remove(id);
            }
        }

        /// <summary>요새 몫 n개를 구간 요새들에 나눠 예약합니다. 실수요가 큰 요새부터 1개씩입니다.</summary>
        private void Reserve(Cart cart, List<Node> forts, Res resource, int count)
        {
            var left = new int[forts.Count];
            for (int i = 0; i < left.Length; i++)
            {
                left[i] = NeedOf(forts[i], resource);
            }

            for (int unitIndex = 0; unitIndex < count; unitIndex++)
            {
                int bestIndex = -1;
                for (int i = 0; i < left.Length; i++)
                {
                    if (left[i] > 0 && (bestIndex < 0 || left[i] > left[bestIndex]))
                    {
                        bestIndex = i;
                    }
                }

                if (bestIndex < 0)
                {
                    break;
                }

                left[bestIndex]--;
                AddPlan(cart, forts[bestIndex], resource, 1);
            }
        }

        /// <summary>노선 점 i에서 방향 d로 정거장을 하나씩 지나며 cb를 부릅니다. cb가 true면 멈춥니다.</summary>
        private void Walk(Line line, int i, int direction, Func<Node, bool> visitor)
        {
            var points = line.Points;
            int pointCount = points.Count;
            if (pointCount < 2)
            {
                return;
            }

            for (int stepIndex = 0; stepIndex < 2 * pointCount + 2; stepIndex++)
            {
                int nextIndex = i + direction;
                if (line.Loop)
                {
                    nextIndex = (nextIndex + pointCount) % pointCount;
                }
                else if (nextIndex < 0 || nextIndex >= pointCount)
                {
                    direction = -direction;
                    nextIndex = i + direction;
                }
                i = nextIndex;
                int id = points[i].NodeId;
                if (id >= 0 && visitor(NodeById(id)))
                {
                    return;
                }
            }
        }

        /// <summary>마차 위치에서 다음 창고 전까지의 요새들과 도착 창고입니다. 같은 창고로 돌아오면 dest는 null입니다.</summary>
        private (List<Node> forts, Node destination) SegmentFrom(Line line, Cart cart, int fromId)
        {
            var forts = new List<Node>();
            Node destination = null;
            Walk(line, cart.PointIndex, cart.Direction, node =>
            {
                if (node.Type == NodeType.Warehouse)
                {
                    if (node.Id != fromId)
                    {
                        destination = node;
                    }

                    return true;
                }
                if (node.Type == NodeType.Fort && !forts.Contains(node))
                {
                    forts.Add(node);
                }

                return false;
            });
            return (forts, destination);
        }

        /// <summary>창고에서 출발하는 모든 구간의 요새입니다. 순환 노선은 진행 방향만 봅니다.</summary>
        private List<Node> WarehouseForts(Node warehouse)
        {
            var outList = new List<Node>();
            foreach (var line in LinesWith(warehouse.Id))
            {
                int warehouseIndex = line.Points.FindIndex(point => point.NodeId == warehouse.Id);
                if (warehouseIndex < 0 || line.Points.Count < 2)
                {
                    continue;
                }

                var dirs = new List<int>();
                if (line.Loop)
                {
                    foreach (var cart in line.Carts)
                    {
                        if (!dirs.Contains(cart.Direction))
                        {
                            dirs.Add(cart.Direction);
                        }
                    }
                }
                else
                {
                    dirs.Add(1);
                    dirs.Add(-1);
                }
                if (dirs.Count == 0)
                {
                    dirs.Add(1);
                }

                foreach (int direction in dirs)
                {
                    Walk(line, warehouseIndex, direction, node =>
                    {
                        if (node.Type == NodeType.Warehouse)
                        {
                            return true;
                        }

                        if (node.Type == NodeType.Fort && !outList.Contains(node))
                        {
                            outList.Add(node);
                        }

                        return false;
                    });
                }
            }
            return outList;
        }

        /// <summary>창고 목표량 = min(자원 몫, 구간 요새 실수요 합 + 올림(WH_RESERVE x 자원 몫))입니다.</summary>
        public int WarehouseTarget(Node warehouse, Res resource) => ComputeWarehouseTarget(warehouse, resource, WarehouseForts(warehouse));

        private int ComputeWarehouseTarget(Node warehouse, Res resource, List<Node> forts)
        {
            int quota = WarehouseQuota(warehouse, resource, forts), need = 0;
            foreach (var fort in forts)
            {
                need += NeedOf(fort, resource);
            }

            return Math.Min(quota, need + (int)Math.Ceiling(Balance.WH_RESERVE * quota));
        }

        // 마차를 목표량에 가깝게 만들며 옮긴 개수를 돌려줌. 한 개씩 옮겨 창고와 마차 모두 총량을 넘는 순간이 없음.
        // 창고는 자원 몫까지만 받음. 양쪽이 가득 차 옮기지 못하면 한 개씩 맞바꿈
        private int Exchange(Line line, Cart cart, Node warehouse, int[] goals)
        {
            var quotas = new[] { WarehouseQuota(warehouse, Res.Food), WarehouseQuota(warehouse, Res.Weapon) };
            bool CanDrop(Res resource) => cart.Get(resource) > goals[(int)resource] && warehouse.Get(resource) < quotas[(int)resource];
            bool CanTake(Res resource) => cart.Get(resource) < goals[(int)resource] && warehouse.Get(resource) > 0;
            void Move(Res resource, int toWarehouse)
            {
                cart.Add(resource, -toWarehouse);
                warehouse.Add(resource, toWarehouse);
            }

            int moved = 0;
            bool progressed = true;
            while (progressed)
            {
                progressed = false;
                foreach (var resource in s_resources)
                {
                    if (CanDrop(resource) && WarehouseFree(warehouse) > 0)
                    {
                        Move(resource, 1);
                        moved++;
                        progressed = true;
                    }

                    if (CanTake(resource) && CartRoom(cart) > 0)
                    {
                        Move(resource, -1);
                        moved++;
                        progressed = true;
                    }
                }

                if (progressed)
                {
                    continue;
                }

                foreach (var dropped in s_resources)
                {
                    var taken = dropped == Res.Food ? Res.Weapon : Res.Food;
                    if (CanDrop(dropped) && CanTake(taken))
                    {
                        Move(dropped, 1);
                        Move(taken, -1);
                        moved += 2;
                        progressed = true;
                        break;
                    }
                }
            }

            return moved;
        }

        private int ArriveWarehouse(Line line, Cart cart, Node here)
        {
            ReleasePlan(cart, -1);                                // 1. 남아 있던 예약 해제
            var segment = SegmentFrom(line, cart, here.Id);              // 2. 구간 파악
            int moved = 0;
            bool full = false;
            cart.TransferFood = cart.TransferWeapon = 0;
            int capacity = CartCapacity(cart);
            var pool = new[] { here.Food + cart.Food, here.Weapon + cart.Weapon };
            var fortShare = AllocateToForts(cart, segment.forts, capacity, pool);   // 3. 요새 몫
            var transfer = new int[2];
            foreach (var resource in s_resources)
            {
                int index = (int)resource;
                Reserve(cart, segment.forts, resource, fortShare[index]);           // 4. 예약
                if (segment.destination == null)
                {
                    continue;
                }

                var next = segment.destination;                                     // 5. 도착 창고 몫 (충족률 맞추기)
                int targetHere = WarehouseTarget(here, resource), targetNext = WarehouseTarget(next, resource), spareHere = pool[index] - fortShare[index], stockNext = next.Get(resource);
                int x = 0;
                if (targetHere + targetNext > 0)
                {
                    x = (int)Math.Floor((double)(spareHere * targetNext - stockNext * targetHere) / (targetHere + targetNext));
                    x = Math.Min(Math.Min(x, targetNext - stockNext), spareHere);
                }

                transfer[index] = x < Math.Max(1, RoundToInt(Balance.WH_MIN_TRANSFER)) ? 0 : x;
            }

            // 요새 몫을 뺀 자리에 창고 몫이 다 안 들어가면 두 자원을 요청 비율대로 줄임
            int room = capacity - fortShare[0] - fortShare[1], wanted = transfer[0] + transfer[1];
            if (wanted > room)
            {
                transfer[0] = (int)Math.Round(room * (double)transfer[0] / wanted);
                transfer[1] = room - transfer[0];
            }

            cart.TransferFood = transfer[0];
            cart.TransferWeapon = transfer[1];
            var goals = new[] { fortShare[0] + transfer[0], fortShare[1] + transfer[1] };
            moved += Exchange(line, cart, here, goals);              // 6. 목표 적재량에 맞춘다
            foreach (var resource in s_resources)
            {
                if (cart.Get(resource) > goals[(int)resource])
                {
                    full = true;                                    // 7. 못 내린 짐은 마차에 남는다
                }
            }

            if (moved > 0)
            {
                here.Pulse = .5f;
            }

            if (full)
            {
                Bark("whfull", LineTexts.One("aide", "창고에 더 내려놓을 자리가 없습니다. 실어 갈 노선을 잇거나 창고의 적재 수량을 올려 주십시오."), 40f);
            }

            return moved;
        }

        private int ArriveFort(Line line, Cart cart, Node fort)
        {
            int deliveredTotal = 0;
            // 1. 이 요새에 예약해 둔 몫을 내림 (빈 칸, 적재량 한도 안에서). 예약은 내린 양과 상관없이 푼다
            foreach (var resource in s_resources)
            {
                int amount = Math.Min(Math.Min(PlanOf(cart, fort, resource), Math.Max(0, FortCap - fort.Get(resource))), cart.Get(resource));
                fort.Add(resource, amount);
                cart.Add(resource, -amount);
                deliveredTotal += amount;
            }
            ReleasePlan(cart, fort.Id);
            // 2. 남은 요새들의 예약 몫을 뺀 여분은 요새끼리 나눔: 실수요가 큰 요새부터 1개씩, 이 요새는 자기 몫만
            var rest = FortsOnRoute(line, cart);
            rest.Remove(fort);
            var group = new List<Node> { fort };
            group.AddRange(rest);
            foreach (var resource in s_resources)
            {
                int extra = cart.Get(resource);
                foreach (var node in rest)
                {
                    extra -= PlanOf(cart, node, resource);
                }

                if (extra <= 0)
                {
                    continue;
                }

                var fillLevels = new int[group.Count];
                for (int i = 0; i < fillLevels.Length; i++)
                {
                    fillLevels[i] = group[i].Get(resource) + group[i].Reserved(resource);
                }

                int mine = 0;
                for (int unitIndex = 0; unitIndex < extra; unitIndex++)
                {
                    int bestIndex = -1;
                    for (int i = 0; i < fillLevels.Length; i++)
                    {
                        if (fillLevels[i] < FortCap && (bestIndex < 0 || fillLevels[i] < fillLevels[bestIndex]))
                        {
                            bestIndex = i;
                        }
                    }

                    if (bestIndex < 0)
                    {
                        break;
                    }

                    fillLevels[bestIndex]++;
                    if (bestIndex == 0)
                    {
                        mine++;
                    }
                }
                fort.Add(resource, mine);
                cart.Add(resource, -mine);
                deliveredTotal += mine;
            }
            if (deliveredTotal > 0)
            {
                fort.Pulse = .5f;
                Delivered += deliveredTotal;
            }

            return deliveredTotal;
        }

        // 정거장에서 일을 보고 싣거나 내린 개수를 돌려줌
        private int Serve(Line line, Cart cart, Node node)
        {
            if (node.Type == NodeType.Fort)
            {
                return ArriveFort(line, cart, node);
            }

            if (node.Type == NodeType.Warehouse)
            {
                return ArriveWarehouse(line, cart, node);
            }

            return IsProducer(node) ? LoadFromProducer(line, cart, node) : 0;
        }

        private int LoadFromProducer(Line line, Cart cart, Node node)
        {
            // 노선에 요새나 창고가 있을 때만, 경로를 보고 정한 몫까지 싣는다
            bool hasFortOrWarehouse = false;
            foreach (int id in line.Nodes)
            {
                var nodeType = NodeById(id).Type;
                if (nodeType == NodeType.Fort || nodeType == NodeType.Warehouse)
                {
                    hasFortOrWarehouse = true;
                    break;
                }
            }
            if (!hasFortOrWarehouse)
            {
                return 0;
            }

            var resource = ProductOf(node);
            int target = CartTargets(line, cart, node)[(int)resource];
            int take = PickupShare(line, cart, node, Math.Max(0, Math.Min(target - cart.Get(resource), CartRoom(cart))));
            node.Stock -= take;
            cart.Add(resource, take);
            return take;
        }

        /// <summary>마차의 현재 위치와 방향에서 다음 창고 전까지 지날 요새들입니다. 현재 위치는 제외하고 만나는 순서대로입니다.</summary>
        private List<Node> FortsOnRoute(Line line, Cart cart)
        {
            var outList = new List<Node>();
            Walk(line, cart.PointIndex, cart.Direction, node =>
            {
                if (node.Type == NodeType.Warehouse)
                {
                    return true;
                }

                if (node.Type == NodeType.Fort && !outList.Contains(node))
                {
                    outList.Add(node);
                }

                return false;
            });
            return outList;
        }

        // 같은 노선에서 같은 방향으로 가는 마차는 속도가 같아, 한 번 겹치면 계속 한 대처럼 다님.
        // 가까이 있으면 목록에서 뒤인 마차가 간격이 벌어질 때까지 기다림. 앞 순서 마차는 기다리지 않으므로 서로 막히지 않음
        private static bool MustKeepGap(Line line, Cart cart)
        {
            foreach (var other in line.Carts)
            {
                if (other == cart)
                {
                    return false;
                }

                if (other.Direction == cart.Direction && Vec2.Distance(other.Position, cart.Position) < CartMinGap)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>같은 방향으로 가는 마차 사이의 최소 간격(월드 단위)입니다. 마차 그림 길이보다 조금 깁니다.</summary>
        public const float CartMinGap = 40f;

        private void StepCart(Line line, Cart cart, float dt)
        {
            var points = line.Points;
            if (points.Count < 2)
            {
                cart.Position = NodeById(line.Id).Position;
                return;
            }
            if (cart.Dwell > 0f)
            {
                cart.Dwell -= dt;
                return;
            }

            if (MustKeepGap(line, cart))
            {
                return;
            }

            float move = CartSpeed(line) * dt;
            int guard = 0;
            while (move > 0f && guard++ < 12)
            {
                var targetPoint = points[cart.PointIndex];
                float dx = targetPoint.Position.X - cart.Position.X, dy = targetPoint.Position.Y - cart.Position.Y, distance = MathF.Sqrt(dx * dx + dy * dy);
                if (distance <= move)
                {
                    cart.Position = targetPoint.Position;
                    move -= distance;
                    if (targetPoint.NodeId >= 0)
                    {
                        // 싣거나 내린 것이 있을 때만 멈추고, 없으면 그대로 지나감
                        var stop = NodeById(targetPoint.NodeId);
                        cart.Dwell = Serve(line, cart, stop) > 0 ? DwellAt(line, stop) : 0f;
                    }
                    int nextIndex = cart.PointIndex + cart.Direction;
                    if (line.Loop)
                    {
                        nextIndex = (nextIndex + points.Count) % points.Count;     // 순환: 한 방향으로 계속
                    }
                    else if (nextIndex < 0 || nextIndex >= points.Count)
                    {
                        cart.Direction *= -1;
                        nextIndex = cart.PointIndex + cart.Direction;
                    }
                    cart.PointIndex = nextIndex;
                    if (cart.Dwell > 0f)
                    {
                        break;
                    }
                }
                else
                {
                    cart.Position.X += dx / distance * move;
                    cart.Position.Y += dy / distance * move;
                    cart.Angle = MathF.Atan2(dy, dx);
                    move = 0f;
                }
            }
        }
    }
}
