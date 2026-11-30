using System;
using System.Globalization;

namespace LineDefense.Core
{
    // 시뮬레이션 진행과 치트
    public sealed partial class Game
    {
        // ---------- 시뮬레이션 ----------

        /// <summary>dt초만큼 진행합니다. 보급을 고르는 동안과 종료 상태에서는 아무것도 하지 않습니다.</summary>
        public void Step(float dt)
        {
            if (Phase == Phase.Reward || Phase == Phase.Over)
            {
                return;
            }

            ElapsedTime += dt;
            foreach (var node in Nodes)
            {
                if (node.Type != NodeType.Farm && node.Type != NodeType.Forge)
                {
                    continue;
                }

                node.ProdTimer += dt;
                if (node.ProdTimer >= Balance.PROD_RATE)
                {
                    node.ProdTimer = 0f;
                    if (node.Stock < RoundToInt(Balance.PROD_CAP))
                    {
                        node.Stock++;
                    }
                    else
                    {
                        Bark("full", LineTexts.One("aide", "재고가 가득 찬 농장이나 대장간이 있습니다. 마차로 실어 내지 않으면 생산이 멈춥니다."));
                    }
                }
            }
            ProducerTimer -= dt;
            if (ProducerTimer <= 0f)
            {
                ProducerTimer = Balance.PRODUCER_EVERY;
                int farmCount = 0, forgeCount = 0;
                foreach (var node in Nodes)
                {
                    if (node.Type == NodeType.Farm)
                    {
                        farmCount++;
                    }
                    else if (node.Type == NodeType.Forge)
                    {
                        forgeCount++;
                    }
                }
                SpawnProducer(farmCount < forgeCount ? NodeType.Farm : forgeCount < farmCount ? NodeType.Forge : (_random.NextDouble() < .5 ? NodeType.Farm : NodeType.Forge));
            }
            foreach (var line in Lines)
            {
                foreach (var cart in line.Carts)
                {
                    StepCart(line, cart, dt);
                }
            }

            // 창고가 요청량이 있는데 30초 넘게 비어 있으면 안내함 (60초 간격)
            foreach (var node in Nodes)
            {
                if (node.Type != NodeType.Warehouse)
                {
                    continue;
                }

                bool empty = node.Food + node.Weapon == 0 && (WarehouseTarget(node, Res.Food) > 0 || WarehouseTarget(node, Res.Weapon) > 0) && LineCountWith(node.Id) > 0;
                node.EmptyTimer = empty ? node.EmptyTimer + dt : 0f;
                if (node.EmptyTimer > 30f)
                {
                    Bark("whempty", LineTexts.One("aide", "전방 창고가 비었습니다. 생산 노선이나 다른 창고와 이어 주십시오."), 60f);
                }
            }

            StepForts(dt);
            // 스킬로 쓰러진 몬스터를 같은 틱에 처리하도록 몬스터보다 먼저 진행함
            Skill.Step(this, dt);
            StepMonsters(dt);
            StepPhase(dt);

            Flash = MathF.Max(0f, Flash - dt);
            if (Wall < WallMax * .5f)
            {
                Bark("wall50", LineTexts.One("aide", "성벽이 절반 넘게 무너졌습니다!"));
            }

            if (Wall <= 0f)
            {
                Wall = 0f;
                Phase = Phase.Over;
                Emit(new GameEvent { Type = GameEventType.GameOver });
            }
        }

        private void StepForts(float dt)
        {
            foreach (var fort in Nodes)
            {
                if (fort.Type != NodeType.Fort)
                {
                    continue;
                }

                fort.Pulse = MathF.Max(0f, fort.Pulse - dt);
                // 식량은 전투와 상관없이 정해진 간격마다 1개씩 줄고, 남은 비율이 공격력이 됨
                fort.FoodTimer += dt;
                if (fort.FoodTimer >= FortFoodEvery(fort))
                {
                    fort.FoodTimer = 0f;
                    fort.Food = Math.Max(0, fort.Food - 1);
                }

                if (fort.Food <= 0)
                {
                    Bark("starve", LineTexts.One("aide", "식량이 떨어진 요새가 공격을 멈췄습니다! 식량 마차를 보내 주십시오."), 35f);
                }
                else if (Phase == Phase.Wave && fort.Weapon <= 0 && fort.Ammo <= 0)
                {
                    Bark("dry", LineTexts.One("aide", "화살이 바닥났습니다! 대장간에서 무기를 날라야 합니다."), 35f);
                }

                fort.Cooldown -= dt;
                // 식량이 없거나 반올림한 피해가 0이면 공격하지 않음
                if (fort.Cooldown <= 0f && FortDamage(fort) > 0 && (fort.Ammo >= 1f || fort.Weapon > 0))
                {
                    Monster monster = null;
                    float bestDistance = Balance.RANGE;
                    foreach (var candidate in Monsters)
                    {
                        float distance = Vec2.Distance(fort.Position, candidate.Position);
                        if (distance < bestDistance && candidate.Alpha > .5f)
                        {
                            bestDistance = distance;
                            monster = candidate;
                        }
                    }
                    if (monster != null)
                    {
                        if (fort.Ammo < 1f)
                        {
                            fort.Weapon--;
                            fort.Ammo += FortShotsPerWeapon(fort);
                        }
                        fort.Ammo--;
                        fort.Cooldown = FortCooldown(fort);
                        monster.Hp -= FortDamage(fort);
                        monster.HitFlash = .12f;
                        Emit(new GameEvent { Type = GameEventType.Shot, From = fort.Position, To = monster.Position });
                    }
                }
            }
        }

        private void StepMonsters(float dt)
        {
            foreach (var monster in Monsters)
            {
                monster.Alpha = MathF.Min(1f, monster.Alpha + dt * 1.2f);
                monster.HitFlash = MathF.Max(0f, monster.HitFlash - dt);
                float dx = monster.Position.X, dy = monster.Position.Y - WallRadius, distance = MathF.Sqrt(dx * dx + dy * dy);
                // 성벽 그림의 바깥 면(총안 포함)에 닿으면 멈춰 성벽을 침. 몸이 성벽 그림 안으로 들어가지 않게 몸 반지름만큼 앞에서 멈춤
                if (distance > WallShape.Outer(MathF.Atan2(dy, dx)) + MonsterStopGap * monster.Size)
                {
                    monster.Position.X -= dx / distance * monster.Speed * dt;
                    monster.Position.Y -= dy / distance * monster.Speed * dt;
                    monster.BobPhase += dt * 8f;
                }
                else
                {
                    if (!CheatInvincible)
                    {
                        float damage = dt * Balance.Monster(monster.Type).Attack;
                        Wall -= damage;
                        // 피해가 1 쌓일 때마다 표시용으로 알림
                        monster.WallAcc += damage;
                        if (monster.WallAcc >= 1f)
                        {
                            int wholeDamage = (int)monster.WallAcc;
                            monster.WallAcc -= wholeDamage;
                            Emit(new GameEvent { Type = GameEventType.WallHit, From = monster.Position, Amount = wholeDamage });
                        }
                    }
                    Flash = .25f;
                    monster.BobPhase += dt * 16f;
                }
            }
            for (int i = Monsters.Count - 1; i >= 0; i--)
            {
                var monster = Monsters[i];
                if (monster.Hp > 0f)
                {
                    continue;
                }

                Emit(new GameEvent { Type = GameEventType.Burst, From = monster.Position });
                // 골드는 표시 계층에서 동전이 HUD로 날아가 들어가게 함
                float gold = MathF.Max(0f, Balance.Monster(monster.Type).Gold);
                Emit(new GameEvent { Type = GameEventType.Kill, From = monster.Position, Amount = gold });
                Monsters.RemoveAt(i);
                Kills++;
                Gold += gold;

                if (Gold >= UpgradeCost(UpgradeType.FortAttack, 0) && AnyFortUpgradable())
                {
                    Bark("canUpg", LineTexts.One("aide", "전리품으로 골드가 모였습니다. 요새를 눌러 강화하실 수 있습니다. 다만 강한 요새는 더 많이 먹고, 빠른 요새는 화살을 더 씁니다."));
                }
            }
        }

        private bool AnyFortUpgradable()
        {
            foreach (var node in Nodes)
            {
                if (node.Type == NodeType.Fort && (node.AttackLevel < MaxUpgradeLevel(UpgradeType.FortAttack) || node.SpeedLevel < MaxUpgradeLevel(UpgradeType.FortSpeed)))
                {
                    return true;
                }
            }

            return false;
        }

        private void StepPhase(float dt)
        {
            StepWave(dt);

            // 보급은 침공과 상관없이 정해진 시간마다 옴
            if (!CheatNoSupply)
            {
                SupplyCountdown -= dt;
            }

            // 같은 틱에 성벽이 무너지면 보급 창과 게임 오버가 겹치므로 성벽이 남아 있을 때만 받음
            if (SupplyCountdown <= 0f && Wall > 0f)
            {
                ArriveSupply();
            }
        }

        private void StepWave(float dt)
        {
            if (Phase == Phase.Countdown)
            {
                Countdown -= dt;
                if (Countdown <= 0f)
                {
                    StartWave();
                }
            }
            else if (Phase == Phase.Wave)
            {
                _spawnTimer -= dt;
                if (_spawnQueue.Count > 0 && _spawnTimer <= 0f)
                {
                    SpawnMonster();
                }

                if (_spawnQueue.Count == 0 && Monsters.Count == 0)
                {
                    CompleteWave();
                }
            }
        }

        private void StartWave()
        {
            Wave++;
            Phase = Phase.Wave;
            // 침투로마다 종류에 따른 수량을 정하고, 침투로를 번갈아 가며 내보냄
            var counts = new int[Routes.Count];
            var threats = new float[Routes.Count];
            var types = new int[Routes.Count];
            for (int i = 0; i < counts.Length; i++)
            {
                counts[i] = RouteMonsterCount(i, Wave);
                threats[i] = RouteThreat(Routes[i], Wave);
                types[i] = RouteType(i);
            }

            _spawnQueue.Clear();
            for (int i = 0, more = 1; more == 1; i++)
            {
                more = 0;
                for (int j = 0; j < counts.Length; j++)
                {
                    if (i < counts[j])
                    {
                        _spawnQueue.Enqueue((Routes[j].Angle, threats[j], types[j]));
                        more = 1;
                    }
                }
            }
            _spawnTimer = 0f;
            Emit(new GameEvent { Type = GameEventType.WaveStart, Key = Wave.ToString(CultureInfo.InvariantCulture) });
            if (Wave == 1)
            {
                Bark("firstWave", LineTexts.FirstWave);
            }
        }

        private void SpawnMonster()
        {
            var entry = _spawnQueue.Dequeue();
            // 다음 몬스터까지는 방금 나온 몬스터 종류의 간격만큼 기다림
            _spawnTimer = MathF.Max(Balance.SPAWN_GAP_MIN, Balance.Monster(entry.Type).SpawnGap - Routes.Count * Balance.SPAWN_GAP_STEP);
            SpawnMonster(entry.Angle, entry.Threat, entry.Type, Wave);
        }

        private void SpawnMonster(float routeAngle, float threat, int type, int wave)
        {
            var stats = Balance.Monster(type);
            float angle = routeAngle + RandomRange(-.05f, .05f), radius = WallRadius + DenDistance + RandomRange(-5f, 15f);
            int health = Math.Max(1, RoundToInt((stats.Health + MathF.Floor(stats.HealthGrow * (wave - 1))) * (Balance.THREAT_HP_A + Balance.THREAT_HP_B * threat)));
            Monsters.Add(new Monster
            {
                Position = new Vec2(MathF.Cos(angle) * radius, WallRadius + MathF.Sin(angle) * radius),
                Hp = health,
                MaxHp = health,
                Type = type,
                Speed = (stats.Speed + wave * stats.SpeedGrow + RandomRange(0f, stats.SpeedRandom)) * (Balance.THREAT_SPD_A + Balance.THREAT_SPD_B * threat),
                Size = (.75f + .25f * threat) * stats.Size,
                Alpha = 0f,
                HitFlash = 0f,
                BobPhase = (float)_random.NextDouble() * 6f,
            });
        }

        // ---------- 치트 ----------

        public void CheatAddGold(float amount)
        {
            Gold += amount;
        }

        public void CheatAddTokens()
        {
            StableTokens = Math.Min(LineColorCount - Lines.Count, StableTokens + 1);
            FortTokens++;
            WarehouseTokens++;
            CartTokens++;
        }

        public void CheatHealWall()
        {
            Wall = WallMax;
        }

        public void CheatSkipCountdown()
        {
            if (Phase == Phase.Countdown)
            {
                Countdown = 0f;
            }
        }

        public void CheatKillAll()
        {
            foreach (var monster in Monsters)
            {
                monster.Hp = 0f;
            }
        }

        /// <summary>남은 몬스터와 대기열을 모두 없애 이번 웨이브를 끝냅니다.</summary>
        public void CheatWinWave()
        {
            _spawnQueue.Clear();
            CheatKillAll();
        }

        public void CheatSetWave(int waveNumber)
        {
            Wave = Math.Max(0, waveNumber);
        }
    }
}
