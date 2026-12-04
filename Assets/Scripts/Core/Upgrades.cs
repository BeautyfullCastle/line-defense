using System;

namespace LineDefense.Core
{
    /// <summary>골드로 올리는 업그레이드입니다. 마차 칸수는 마차마다, 나머지는 건물마다 따로 올립니다.</summary>
    public enum UpgradeType
    {
        CartCapacity, CartSpeed, CartDwell, WarehouseCapacity, WarehouseLines, FortAttack, FortSpeed
    }

    // 업그레이드의 레벨, 비용, 최대 레벨과 레벨에 따른 수치
    public sealed partial class Game
    {
        /// <summary>건물이 아니라 마차마다 올리는 업그레이드인지입니다. <see cref="UpgradeCart"/>로 올립니다.</summary>
        public static bool IsPerCart(UpgradeType type) => type == UpgradeType.CartCapacity;

        /// <summary>업그레이드를 올리는 건물 종류입니다. 마차 업그레이드는 그 마차의 마굿간입니다.</summary>
        public static NodeType UpgradeOwner(UpgradeType type) =>
            type <= UpgradeType.CartDwell ? NodeType.Stable : type <= UpgradeType.WarehouseLines ? NodeType.Warehouse : NodeType.Fort;

        /// <summary>건물의 지금 업그레이드 레벨입니다.</summary>
        public static int UpgradeLevel(Node node, UpgradeType type)
        {
            switch (type)
            {
                case UpgradeType.CartCapacity:
                    return 0;    // 마차가 따로 가짐
                case UpgradeType.CartSpeed:
                    return node.CartSpeedLevel;
                case UpgradeType.CartDwell:
                    return node.CartDwellLevel;
                case UpgradeType.WarehouseCapacity:
                    return node.StorageLevel;
                case UpgradeType.WarehouseLines:
                    return node.LinesLevel;
                case UpgradeType.FortAttack:
                    return node.AttackLevel;
                default:
                    return node.SpeedLevel;
            }
        }

        /// <summary>지금 레벨 level에서 한 단계 올리는 비용입니다. 1레벨 비용 + 레벨당 증가 × level.</summary>
        public int UpgradeCost(UpgradeType type, int level)
        {
            var balance = Balance;
            switch (type)
            {
                case UpgradeType.CartCapacity:
                    return RoundToInt(balance.STB_CAP_COST + balance.STB_CAP_COSTUP * level);
                case UpgradeType.CartSpeed:
                    return RoundToInt(balance.STB_SPEED_COST + balance.STB_SPEED_COSTUP * level);
                case UpgradeType.CartDwell:
                    return RoundToInt(balance.STB_DWELL_COST + balance.STB_DWELL_COSTUP * level);
                case UpgradeType.WarehouseCapacity:
                    return RoundToInt(balance.WH_CAP_COST + balance.WH_CAP_COSTUP * level);
                case UpgradeType.WarehouseLines:
                    return RoundToInt(balance.WH_LINES_COST + balance.WH_LINES_COSTUP * level);
                case UpgradeType.FortAttack:
                    return RoundToInt(balance.FORT_ATK_UP_COST + balance.FORT_ATK_UP_COSTUP * level);
                default:
                    return RoundToInt(balance.FORT_SPD_UP_COST + balance.FORT_SPD_UP_COSTUP * level);
            }
        }

        /// <summary>최대 레벨입니다. 한계 돌파 보급은 그 종류 건물의 모든 업그레이드 최대 레벨을 올립니다.</summary>
        public int MaxUpgradeLevel(UpgradeType type)
        {
            var owner = UpgradeOwner(type);
            int extra = owner == NodeType.Stable ? StableLimitBreaks * RoundToInt(SupplyValue("capStable"))
                : owner == NodeType.Warehouse ? WarehouseLimitBreaks * RoundToInt(SupplyValue("whUpg"))
                : FortLimitBreaks * RoundToInt(SupplyValue("capFort"));
            return RoundToInt(BaseMaxLevel(type)) + extra;
        }

        private float BaseMaxLevel(UpgradeType type)
        {
            switch (type)
            {
                case UpgradeType.CartCapacity:
                    return Balance.STB_CAP_MAX;
                case UpgradeType.CartSpeed:
                    return Balance.STB_SPEED_MAX;
                case UpgradeType.CartDwell:
                    return Balance.STB_DWELL_MAX;
                case UpgradeType.WarehouseCapacity:
                    return Balance.WH_CAP_MAX;
                case UpgradeType.WarehouseLines:
                    return Balance.WH_LINES_MAX;
                case UpgradeType.FortAttack:
                    return Balance.FORT_ATK_UP_MAX;
                default:
                    return Balance.FORT_SPD_UP_MAX;
            }
        }

        /// <summary>골드로 건물을 한 단계 올립니다. 건물 종류가 다르거나, 최대 레벨이거나, 골드가 모자라면 false입니다.</summary>
        public bool Upgrade(Node node, UpgradeType type)
        {
            if (node == null || IsPerCart(type) || node.Type != UpgradeOwner(type))
            {
                return false;
            }

            int level = UpgradeLevel(node, type), cost = UpgradeCost(type, level);
            if (level >= MaxUpgradeLevel(type) || Gold < cost)
            {
                return false;
            }

            Gold -= cost;
            switch (type)
            {
                case UpgradeType.CartSpeed:
                    node.CartSpeedLevel++;
                    break;
                case UpgradeType.CartDwell:
                    node.CartDwellLevel++;
                    break;
                case UpgradeType.WarehouseCapacity:
                    node.StorageLevel++;
                    break;
                case UpgradeType.WarehouseLines:
                    node.LinesLevel++;
                    break;
                case UpgradeType.FortAttack:
                    node.AttackLevel++;
                    break;
                default:
                    node.SpeedLevel++;
                    break;
            }

            node.Pulse = .5f;
            return true;
        }

        // 마굿간 업그레이드는 그 노선의 마차 전부에 적용됨. 노선 id는 마굿간 id와 같음
        private int StableLevel(Line line, UpgradeType type)
        {
            var stable = NodeById(line.Id);
            return stable == null ? 0 : UpgradeLevel(stable, type);
        }

        /// <summary>마차의 총 적재량입니다.</summary>
        public int CartCapacity(Cart cart) => RoundToInt(UpgradeValue(UpgradeType.CartCapacity, cart.CapacityLevel));

        /// <summary>마차의 다음 칸수 업그레이드 비용입니다.</summary>
        public int CartCapacityCost(Cart cart) => UpgradeCost(UpgradeType.CartCapacity, cart.CapacityLevel);

        /// <summary>골드로 이 마차의 칸수만 한 단계 올립니다. 최대 레벨이거나 골드가 모자라면 false입니다.</summary>
        public bool UpgradeCart(Cart cart)
        {
            if (cart == null || cart.CapacityLevel >= MaxUpgradeLevel(UpgradeType.CartCapacity) || Gold < CartCapacityCost(cart))
            {
                return false;
            }

            Gold -= CartCapacityCost(cart);
            cart.CapacityLevel++;
            return true;
        }

        /// <summary>노선 마차의 이동 속도입니다.</summary>
        public float CartSpeed(Line line) => UpgradeValue(UpgradeType.CartSpeed, StableLevel(line, UpgradeType.CartSpeed));

        /// <summary>노선 마차가 정거장에서 멈추는 시간(초)입니다.</summary>
        public float CartDwell(Line line) => UpgradeValue(UpgradeType.CartDwell, StableLevel(line, UpgradeType.CartDwell));

        /// <summary>마차가 이 정거장에서 멈추는 시간(초)입니다. 창고에서는 WH_DWELL_RATE만큼 줄어듭니다.</summary>
        public float DwellAt(Line line, Node stop) =>
            CartDwell(line) * (stop != null && stop.Type == NodeType.Warehouse ? MathF.Max(0f, Balance.WH_DWELL_RATE) : 1f);

        /// <summary>창고의 총 보관 칸 수입니다.</summary>
        public int WarehouseCapacity(Node warehouse) => RoundToInt(UpgradeValue(UpgradeType.WarehouseCapacity, warehouse.StorageLevel));

        /// <summary>창고에 이을 수 있는 노선 수입니다.</summary>
        public int WarehouseLineLimit(Node warehouse) => RoundToInt(UpgradeValue(UpgradeType.WarehouseLines, warehouse.LinesLevel));

        /// <summary>
        /// 업그레이드가 level일 때의 대표 수치입니다. 마차 칸수·이동 속도·상하차 시간(초), 창고 칸·연결 노선 수, 요새 공격력·공격 간격(초).
        /// 칸 수와 노선 수는 반올림 전 값입니다. 다음 레벨 값을 미리 보일 때도 씁니다.
        /// </summary>
        public float UpgradeValue(UpgradeType type, int level)
        {
            var balance = Balance;
            switch (type)
            {
                case UpgradeType.CartCapacity:
                    return balance.CART_BASE_CAP + balance.STB_CAP_STEP * level;
                case UpgradeType.CartSpeed:
                    return balance.CART_BASE_SPEED * (1f + balance.STB_SPEED_STEP * level);
                case UpgradeType.CartDwell:
                    return balance.DWELL / (1f + balance.STB_DWELL_STEP * level);
                case UpgradeType.WarehouseCapacity:
                    return balance.WH_BASE_CAP + balance.WH_CAP_STEP * level;
                case UpgradeType.WarehouseLines:
                    return balance.WH_BASE_LINES + balance.WH_LINES_STEP * level;
                case UpgradeType.FortAttack:
                    return balance.FORT_ATK * (1f + balance.FORT_ATK_UP_STEP * level);
                default:
                    return balance.FORT_CD / (1f + balance.FORT_SPD_UP_STEP * level);
            }
        }

        /// <summary>업그레이드하지 않은 창고의 보관 칸 수입니다.</summary>
        public int BaseWarehouseCapacity => RoundToInt(Balance.WH_BASE_CAP);

        /// <summary>개척지가 넓어지는 웨이브 주기입니다.</summary>
        public int ExpandEvery => Math.Max(1, RoundToInt(Balance.EXPAND_EVERY));
    }
}
