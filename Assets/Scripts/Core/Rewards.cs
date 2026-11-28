using System;
using System.Collections.Generic;

namespace LineDefense.Core
{
    // 웨이브 사이 보급 선택지
    public sealed partial class Game
    {
        private sealed class RewardDef
        {
            public string Icon;
            public Func<string> Title;
            public Func<string> Desc;
            public Func<bool> Ok;
            public Action Apply;
        }

        private readonly Dictionary<string, RewardDef> _rewards = new Dictionary<string, RewardDef>();
        private readonly List<string> _rewardKeys = new List<string>();

        /// <summary>정비 단계에 들어갈 때 채워지는 선택지 키 목록입니다.</summary>
        public List<string> RewardChoices = new List<string>();

        private string SupplyName(string k) => Supplies[k].Name;
        private string Times(string k) => SupplyValue(k) > 1f ? " ×" + FormatNumber(SupplyValue(k)) : "";

        private bool HasWarehouse()
        {
            if (WarehouseTokens > 0)
            {
                return true;
            }

            foreach (var node in Nodes)
            {
                if (node.Type == NodeType.Warehouse)
                {
                    return true;
                }
            }

            return false;
        }

        private void DefineReward(string key, string icon, Func<string> title, Func<string> desc, Func<bool> isEligible, Action apply)
        {
            _rewards[key] = new RewardDef { Icon = icon, Title = title, Desc = desc, Ok = isEligible, Apply = apply };
            _rewardKeys.Add(key);
        }

        private void BuildRewards()
        {
            DefineReward("stable", "stable", () => SupplyName("stable") + Times("stable"), () => "새 노선과 마차 한 대",
                () => Lines.Count + StableTokens < LineColorCount,
                () => StableTokens = Math.Min(LineColorCount - Lines.Count, StableTokens + RoundToInt(SupplyValue("stable"))));
            DefineReward("fort", "fort", () => SupplyName("fort") + Times("fort"), () => "사거리 안의 몬스터를 공격",
                () => true, () => FortTokens += RoundToInt(SupplyValue("fort")));
            DefineReward("warehouse", "wh", () => SupplyName("warehouse") + Times("warehouse"),
                () => "여러 노선을 잇는 환승 거점 · 자원 " + BaseWarehouseCapacity + "개 보관", () => true, () =>
                {
                    int warehouseCount = WarehouseTokens;
                    foreach (var node in Nodes)
                    {
                        if (node.Type == NodeType.Warehouse)
                        {
                            warehouseCount++;
                        }
                    }

                    WarehouseTokens += RoundToInt(SupplyValue("warehouse"));
                    if (warehouseCount >= 1)
                    {
                        Bark("wh2", LineTexts.One("aide", "창고를 성벽 가까이에 하나 더 두면, 전방 요새들이 가까운 곳에서 보급받습니다."));
                    }
                });
            DefineReward("cartExtra", "cart", () => SupplyName("cartExtra") + Times("cartExtra"), () => "원하는 노선에 마차를 한 대 더 배치",
                () => true, () => CartTokens += RoundToInt(SupplyValue("cartExtra")));
            DefineReward("gold", "gold", () => SupplyName("gold") + " · " + GoldSupplyAmount() + "골드",
                () => "즉시 지급 · 보유 " + FormatNumber(Gold) + " → " + FormatNumber(Gold + GoldSupplyAmount()) + "골드",
                () => GoldSupplyAmount() > 0, () => Gold += GoldSupplyAmount());
            DefineReward("wall", "wall", () => SupplyName("wall"), () => "성벽 내구도 +" + FormatNumber(Balance.WALL_REPAIR),
                () => Wall < WallMax, () => Wall = MathF.Min(WallMax, Wall + Balance.WALL_REPAIR));
            // 한계 돌파: 그 종류 건물의 어떤 업그레이드가 최대 레벨 근처(1단계 이하 남음)일 때만 나옴
            DefineReward("capStable", "capup", () => SupplyName("capStable"),
                () => "모든 마굿간의 업그레이드 3종 최대 레벨 +" + FormatNumber(SupplyValue("capStable")),
                () => SupplyValue("capStable") > 0f && AnyNearMax(NodeType.Stable), () => StableLimitBreaks++);
            DefineReward("whUpg", "capup", () => SupplyName("whUpg"),
                () => "모든 창고의 적재 수량 · 연결 노선 최대 레벨 +" + FormatNumber(SupplyValue("whUpg")),
                () => SupplyValue("whUpg") > 0f && AnyNearMax(NodeType.Warehouse), () => WarehouseLimitBreaks++);
            DefineReward("capFort", "capup", () => SupplyName("capFort"),
                () => "모든 요새의 공격력 · 공격 속도 최대 레벨 +" + FormatNumber(SupplyValue("capFort")),
                () => SupplyValue("capFort") > 0f && AnyNearMax(NodeType.Fort), () => FortLimitBreaks++);
        }

        private bool AnyNearMax(NodeType owner)
        {
            if (owner == NodeType.Stable)
            {
                foreach (var line in Lines)
                {
                    foreach (var cart in line.Carts)
                    {
                        if (cart.CapacityLevel >= MaxUpgradeLevel(UpgradeType.CartCapacity) - 1)
                        {
                            return true;
                        }
                    }
                }
            }

            foreach (var node in Nodes)
            {
                if (node.Type != owner)
                {
                    continue;
                }

                foreach (UpgradeType type in Enum.GetValues(typeof(UpgradeType)))
                {
                    if (!IsPerCart(type) && UpgradeOwner(type) == owner && UpgradeLevel(node, type) >= MaxUpgradeLevel(type) - 1)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public string RewardTitle(string key) => _rewards[key].Title();
        public string RewardDesc(string key) => _rewards[key].Desc();
        public string RewardIcon(string key) => _rewards[key].Icon;

        /// <summary>이번 정비에 나올 수 있는지 확인합니다: 가중치, 첫 등장 웨이브, 최대 선택 횟수, 보상 자체 조건 순입니다.</summary>
        private bool Eligible(string k)
        {
            if (!Supplies.TryGetValue(k, out var supply) || !_rewards.TryGetValue(k, out var reward))
            {
                return false;
            }

            // 첫 침공 전에 온 보급은 1웨이브로 봄
            if (!(supply.Weight > 0f) || Math.Max(1, Wave) < supply.FirstWave)
            {
                return false;
            }

            _pickCounts.TryGetValue(k, out int pickCount);
            if (supply.MaxPicks > 0 && pickCount >= supply.MaxPicks)
            {
                return false;
            }

            return reward.Ok();
        }

        /// <summary>선택지 3개를 가중치 비율로 뽑습니다(중복 없음). 성벽이 70% 미만이면 성벽 보수를 먼저 넣습니다.</summary>
        private List<string> RewardSet()
        {
            var pool = new List<string>();
            foreach (var k in _rewardKeys)
            {
                if (Eligible(k))
                {
                    pool.Add(k);
                }
            }

            var set = new List<string>();
            if (pool.Contains("wall") && Wall < WallMax * .7f)
            {
                set.Add("wall");
            }

            while (set.Count < 3)
            {
                var cand = pool.FindAll(k => !set.Contains(k));
                if (cand.Count == 0)
                {
                    break;
                }

                float totalWeight = 0f;
                foreach (var k in cand)
                {
                    totalWeight += Supplies[k].Weight;
                }

                float roll = (float)_random.NextDouble() * totalWeight;
                string chosen = cand[cand.Count - 1];
                foreach (var k in cand)
                {
                    roll -= Supplies[k].Weight;
                    if (roll < 0f)
                    {
                        chosen = k;
                        break;
                    }
                }
                set.Add(chosen);
            }
            return set;
        }

        /// <summary>보급 창의 안내 문구입니다.</summary>
        public string UpcomingNote() => "중앙이 허가한 권한 중 하나를 고르세요.";

        /// <summary>보급과 함께 온 황실 전령의 인용구입니다. 보급이 올 때마다 다음 문구를 씁니다.</summary>
        public string RewardQuote() => LineTexts.MsgQuotes[Math.Max(0, SupplyCount - 1) % LineTexts.MsgQuotes.Length];

        // 보급 시간이 되면 선택지를 만들고 고를 때까지 멈춤. 고를 것이 하나도 없으면 이번 보급은 건너뜀
        private void ArriveSupply()
        {
            SupplyCountdown = MathF.Max(MinSupplyInterval, Balance.SUPPLY_EVERY);
            var choices = RewardSet();
            if (choices.Count == 0)
            {
                return;
            }

            SupplyCount++;
            RewardChoices = choices;
            PhaseAfterReward = Phase;
            Phase = Phase.Reward;
            Emit(new GameEvent { Type = GameEventType.RewardReady });
        }

        /// <summary>선택지를 적용하고 보급이 오기 전 단계로 돌아갑니다.</summary>
        public void PickReward(string key)
        {
            if (Phase != Phase.Reward || key == null || !_rewards.TryGetValue(key, out var reward))
            {
                return;
            }

            reward.Apply();
            _pickCounts.TryGetValue(key, out int pickCount);
            _pickCounts[key] = pickCount + 1;
            RewardChoices.Clear();
            Phase = PhaseAfterReward;
        }

        // 웨이브를 막으면 개척지 확장과 침투로 추가를 처리하고 다음 침공을 기다림
        private void CompleteWave()
        {
            var msgs = new List<string>();
            if (Wave % ExpandEvery == 0 && HalfWidth < MaxHalfWidth)
            {
                HalfWidth = MathF.Min(MaxHalfWidth, HalfWidth + ExpandHalfWidth);
                Depth = MathF.Min(MaxDepth, Depth + ExpandDepth);
                WallMax += Balance.WALL_UP;
                Wall += Balance.WALL_UP;
                msgs.Add("개척지 확장");
            }
            if (Wave % RoundToInt(Balance.ROUTE_EVERY) == 0 && Routes.Count < RoundToInt(Balance.ROUTE_MAX))
            {
                AddRoute(false);
                FortTokens += 1;
                msgs.Add("새 침투로 발견");
                msgs.Add("요새 권한 +1");
            }
            if (msgs.Count > 0)
            {
                Toast(string.Join(" · ", msgs));
            }

            Phase = Phase.Countdown;
            Countdown = Balance.BETWEEN;
        }
    }
}
