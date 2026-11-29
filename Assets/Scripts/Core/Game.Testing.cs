using System;

namespace LineDefense.Core
{
    // 레벨툴이 쓰는 시험용 명령
    public sealed partial class Game
    {
        /// <summary>true면 보급 시간이 흐르지 않습니다.</summary>
        public bool CheatNoSupply;

        /// <summary>
        /// 지정한 웨이브를 바로 시작할 상태로 만듭니다. 남은 적은 없애고, 앞으로 건너뛰면 그 사이의 개척과 침투로 추가를 적용합니다.
        /// 뒤로 가면 넓어진 개척지와 늘어난 침투로는 그대로입니다. 보급을 고르는 중이거나 게임이 끝났으면 false입니다.
        /// </summary>
        public bool CheatJumpToWave(int wave)
        {
            if (Phase == Phase.Reward || Phase == Phase.Over)
            {
                return false;
            }

            wave = Math.Clamp(wave, 1, 999);
            Monsters.Clear();
            _spawnQueue.Clear();
            // 진행 중이던 웨이브는 아직 끝내지 않은 것으로 봄
            if (Phase == Phase.Wave)
            {
                Wave = Math.Max(0, Wave - 1);
                Phase = Phase.Countdown;
            }

            while (Wave < wave - 1)
            {
                Wave++;
                CompleteWave();
            }

            Wave = wave - 1;
            Phase = Phase.Countdown;
            Countdown = 0f;
            return true;
        }

        /// <summary>열린 침투로에 번갈아 적을 바로 내보냅니다. 체력과 속도는 지금 웨이브 기준입니다.</summary>
        public void CheatSpawnMonsters(int count)
        {
            if (Routes.Count == 0 || Phase == Phase.Over)
            {
                return;
            }

            // 진행 중인 웨이브의 다음 등장 시간은 건드리지 않음
            float spawnTimer = _spawnTimer;
            for (int i = 0; i < count; i++)
            {
                var route = Routes[i % Routes.Count];
                SpawnMonster(route.Angle, RouteThreatForDisplay(route), RouteType(Routes.IndexOf(route)), Math.Max(1, Wave));
            }

            _spawnTimer = spawnTimer;
        }

        /// <summary>처치 보상 없이 나와 있는 적을 없앱니다. 아직 나오지 않은 적은 남습니다.</summary>
        public void CheatClearMonsters() => Monsters.Clear();

        /// <summary>보급을 지금 받습니다.</summary>
        public void CheatSupplyNow()
        {
            if (Phase == Phase.Countdown || Phase == Phase.Wave)
            {
                ArriveSupply();
            }
        }

        /// <summary>칸수가 줄어 넘친 짐을 덜어냅니다. 덜어낸 짐은 사라집니다.</summary>
        public void TrimToCapacity()
        {
            foreach (var line in Lines)
            {
                foreach (var cart in line.Carts)
                {
                    int excess = cart.Food + cart.Weapon - Math.Max(0, CartCapacity(cart));
                    for (int i = 0; i < excess; i++)
                    {
                        cart.Add(cart.Food >= cart.Weapon ? Res.Food : Res.Weapon, -1);
                    }
                }
            }

            int fortCapacity = Math.Max(0, FortCap), producerCapacity = Math.Max(0, RoundToInt(Balance.PROD_CAP));
            foreach (var node in Nodes)
            {
                if (node.Type == NodeType.Warehouse)
                {
                    int excess = node.Food + node.Weapon - Math.Max(0, WarehouseCapacity(node));
                    for (int i = 0; i < excess; i++)
                    {
                        node.Add(node.Food >= node.Weapon ? Res.Food : Res.Weapon, -1);
                    }
                }
                else if (node.Type == NodeType.Fort)
                {
                    node.Food = Math.Min(node.Food, fortCapacity);
                    node.Weapon = Math.Min(node.Weapon, fortCapacity);
                }
                else if (node.Type == NodeType.Farm || node.Type == NodeType.Forge)
                {
                    node.Stock = Math.Min(node.Stock, producerCapacity);
                }
            }
        }
    }
}
