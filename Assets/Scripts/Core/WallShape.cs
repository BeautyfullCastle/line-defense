using System;

namespace LineDefense.Core
{
    /// <summary>
    /// 성벽 그림에서 뽑은 성벽 모양입니다. 성벽 원 중심(0, WallRadius)에서 본 각도마다 성벽 안쪽 면과 바깥 면까지의 거리를 줍니다.
    /// 몬스터가 멈추는 곳, 요새가 서는 곳, 개척지와 노선이 들어갈 수 있는 곳을 그림과 맞출 때 씁니다.
    /// 값은 WallShape.Data.cs에 있고 Tools/WallProfile/Make-WallProfile.ps1이 만듭니다.
    /// </summary>
    public static partial class WallShape
    {
        private static readonly Vec2 s_center = new Vec2(0f, Game.WallRadius);

        /// <summary>성벽 원 중심에서 본 점의 각도(라디안, 위쪽이 -π/2)입니다.</summary>
        public static float AngleOf(Vec2 point) => MathF.Atan2(point.Y - Game.WallRadius, point.X);

        /// <summary>성벽 원 중심에서 점까지의 거리입니다.</summary>
        public static float DistanceOf(Vec2 point) => Vec2.Distance(point, s_center);

        /// <summary>각도 방향의 성벽 안쪽 면까지 거리입니다.</summary>
        public static float Inner(float angle) => Sample(s_inner, angle);

        /// <summary>각도 방향의 성벽 바깥 면까지 거리입니다. 총안 톱니까지 포함합니다.</summary>
        public static float Outer(float angle) => Sample(s_outer, angle);

        /// <summary>각도 방향의 성벽 두께 가운데까지 거리입니다. 요새가 서는 곳입니다.</summary>
        public static float Middle(float angle) => (Inner(angle) + Outer(angle)) * .5f;

        /// <summary>성벽 원 중심에서 각도 방향으로 거리 radius인 점입니다.</summary>
        public static Vec2 Point(float angle, float radius) => new Vec2(MathF.Cos(angle) * radius, Game.WallRadius + MathF.Sin(angle) * radius);

        /// <summary>점이 성벽 안쪽 면보다 margin 이상 안에 있는지 확인합니다.</summary>
        public static bool InsideInner(Vec2 point, float margin) => DistanceOf(point) <= Inner(AngleOf(point)) - margin;

        // 표는 -π ~ 0을 고르게 나눈 값. 아래쪽 반원(성벽이 없는 쪽)은 가까운 끝 값을 씀
        private static float Sample(float[] table, float angle)
        {
            if (angle > MathF.PI * .5f)
            {
                angle -= MathF.PI * 2f;
            }

            float position = (angle + MathF.PI) / MathF.PI * (table.Length - 1);
            if (position <= 0f)
            {
                return table[0];
            }

            if (position >= table.Length - 1)
            {
                return table[table.Length - 1];
            }

            int index = (int)position;
            float t = position - index;
            return table[index] + (table[index + 1] - table[index]) * t;
        }
    }
}
