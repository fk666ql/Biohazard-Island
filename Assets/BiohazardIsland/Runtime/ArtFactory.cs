using System.Collections.Generic;
using UnityEngine;

namespace BiohazardIsland
{
    // 所有精灵均在本地生成，避免项目依赖外部美术资源。
    public static class ArtFactory
    {
        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();
        private static readonly Color32 Ink = new Color32(9, 20, 29, 255);
        private static readonly Color32 Bone = new Color32(222, 239, 221, 255);

        public static Sprite White => Get("white", () => MakeWhite());
        public static Sprite Arena => Get("arena", () => MakeArena());
        public static Sprite Hazard => Get("hazard", () => MakeHazard());

        public static Sprite Survivor(int index)
        {
            int palette = Mathf.Abs(index) % 4;
            return Get("survivor" + palette, () => MakeSurvivor(palette));
        }

        public static Sprite Enemy(EnemyKind kind)
        {
            return Get("enemy" + kind, () => MakeEnemy(kind));
        }

        public static Sprite Projectile(int team)
        {
            return Get("projectile" + team, () => MakeProjectile(team));
        }

        // 玩家弹丸使用对应武器的轮廓与颜色；敌方弹丸忽略武器外观参数。
        public static Sprite Projectile(int team, int weaponId)
        {
            if (team != 0)
            {
                return Projectile(team);
            }
            int index = weaponId < 0 || weaponId >= Balance.Weapons.Length ? 0 : weaponId;
            return Get("projectile0_w" + index, () => MakePlayerProjectile((WeaponId)index));
        }

        public static Color32 EnemyTint(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Runner: return new Color32(210, 231, 74, 255);
                case EnemyKind.Spitter: return new Color32(183, 104, 218, 255);
                case EnemyKind.Brute: return new Color32(218, 125, 65, 255);
                case EnemyKind.Boss: return new Color32(213, 64, 82, 255);
                default: return new Color32(100, 181, 83, 255);
            }
        }

        public static Sprite Pickup(PickupKind kind)
        {
            return Get("pickup" + kind, () => MakePickup(kind));
        }

        public static Sprite JoystickBase => Get("joystick-base", () => MakeJoystick(false));
        public static Sprite JoystickKnob => Get("joystick-knob", () => MakeJoystick(true));

        // 升级图标统一绘制为白色，由卡片 Image.color 按稀有度着色。
        public static Sprite UpgradeIcon(UpgradeId id)
        {
            return Get("upgrade" + id, () => MakeUpgradeIcon(id));
        }

        private static Sprite Get(string key, System.Func<Sprite> factory)
        {
            Sprite sprite;
            if (!Cache.TryGetValue(key, out sprite) || sprite == null)
            {
                sprite = factory();
                sprite.name = key;
                Cache[key] = sprite;
            }
            return sprite;
        }

        private static Texture2D Texture(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var clear = new Color32[width * height];
            texture.SetPixels32(clear);
            return texture;
        }

        private static Sprite Finish(Texture2D texture, int pixelsPerUnit = 64)
        {
            texture.Apply(false, false);
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), pixelsPerUnit);
        }

        private static void Rect(Texture2D t, int x, int y, int width, int height, Color32 color)
        {
            for (int py = Mathf.Max(0, y); py < Mathf.Min(t.height, y + height); py++)
            {
                for (int px = Mathf.Max(0, x); px < Mathf.Min(t.width, x + width); px++)
                {
                    t.SetPixel(px, py, color);
                }
            }
        }

        private static void Circle(Texture2D t, float cx, float cy, float radius, Color32 color)
        {
            int minX = Mathf.Max(0, Mathf.FloorToInt(cx - radius));
            int maxX = Mathf.Min(t.width - 1, Mathf.CeilToInt(cx + radius));
            int minY = Mathf.Max(0, Mathf.FloorToInt(cy - radius));
            int maxY = Mathf.Min(t.height - 1, Mathf.CeilToInt(cy + radius));
            float r2 = radius * radius;
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    if (dx * dx + dy * dy <= r2)
                    {
                        t.SetPixel(x, y, color);
                    }
                }
            }
        }

        private static void Ellipse(Texture2D t, float cx, float cy, float rx, float ry, Color32 color)
        {
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - ry)); y <= Mathf.Min(t.height - 1, Mathf.CeilToInt(cy + ry)); y++)
            {
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - rx)); x <= Mathf.Min(t.width - 1, Mathf.CeilToInt(cx + rx)); x++)
                {
                    float dx = (x + 0.5f - cx) / rx;
                    float dy = (y + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1f)
                    {
                        t.SetPixel(x, y, color);
                    }
                }
            }
        }

        private static void Line(Texture2D t, Vector2 from, Vector2 to, int thickness, Color32 color)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to) * 2f) + 1;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(from, to, i / (float)steps);
                Circle(t, p.x, p.y, thickness * 0.5f, color);
            }
        }

        private static void Ring(Texture2D t, float cx, float cy, float radius, int thickness, Color32 color)
        {
            float inner = Mathf.Max(0f, radius - thickness);
            for (int y = Mathf.Max(0, Mathf.FloorToInt(cy - radius)); y <= Mathf.Min(t.height - 1, Mathf.CeilToInt(cy + radius)); y++)
            {
                for (int x = Mathf.Max(0, Mathf.FloorToInt(cx - radius)); x <= Mathf.Min(t.width - 1, Mathf.CeilToInt(cx + radius)); x++)
                {
                    float dx = x + 0.5f - cx;
                    float dy = y + 0.5f - cy;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    if (distance <= radius && distance >= inner)
                    {
                        t.SetPixel(x, y, color);
                    }
                }
            }
        }

        private static void Triangle(Texture2D t, Vector2 a, Vector2 b, Vector2 c, Color32 color)
        {
            Vector2 ab = b - a;
            Vector2 ac = c - a;
            float denominator = ab.x * ac.y - ab.y * ac.x;
            if (Mathf.Abs(denominator) < 0.0001f)
            {
                Line(t, a, b, 2, color);
                return;
            }
            int minX = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x))));
            int maxX = Mathf.Min(t.width - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int minY = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, Mathf.Min(b.y, c.y))));
            int maxY = Mathf.Min(t.height - 1, Mathf.CeilToInt(Mathf.Max(a.y, Mathf.Max(b.y, c.y))));
            for (int y = minY; y <= maxY; y++)
            {
                for (int x = minX; x <= maxX; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f) - a;
                    float u = (p.x * ac.y - p.y * ac.x) / denominator;
                    float v = (ab.x * p.y - ab.y * p.x) / denominator;
                    if (u >= 0f && v >= 0f && u + v <= 1f)
                    {
                        t.SetPixel(x, y, color);
                    }
                }
            }
        }

        private static Sprite MakeJoystick(bool knob)
        {
            var t = Texture(128, 128);
            if (knob)
            {
                Circle(t, 64f, 64f, 34f, new Color32(215, 255, 240, 205));
                Ring(t, 64f, 64f, 34f, 3, new Color32(25, 74, 75, 230));
            }
            else
            {
                Circle(t, 64f, 64f, 54f, new Color32(9, 30, 38, 90));
                Ring(t, 64f, 64f, 54f, 5, new Color32(92, 220, 190, 150));
                Ring(t, 64f, 64f, 26f, 2, new Color32(92, 220, 190, 65));
            }
            return Finish(t, 64);
        }

        private static Sprite MakeWhite()
        {
            var t = Texture(8, 8);
            Rect(t, 0, 0, 8, 8, Color.white);
            return Finish(t, 8);
        }

        private static Sprite MakeSurvivor(int palette)
        {
            var suits = new[]
            {
                new Color32(65, 220, 195, 255), new Color32(255, 190, 74, 255),
                new Color32(133, 157, 255, 255), new Color32(235, 111, 168, 255)
            };
            Color32 suit = suits[palette];
            var t = Texture(64, 64);
            Ellipse(t, 31, 11, 19, 7, new Color32(4, 12, 18, 160));
            Rect(t, 17, 11, 10, 16, Ink);
            Rect(t, 36, 11, 10, 16, Ink);
            Rect(t, 19, 12, 7, 13, suit);
            Rect(t, 37, 12, 7, 13, suit);
            Circle(t, 32, 33, 23, Ink);
            Rect(t, 15, 20, 34, 24, suit);
            Circle(t, 32, 41, 17, suit);
            Circle(t, 32, 42, 13, Bone);
            Rect(t, 23, 38, 25, 11, Ink);
            Rect(t, 26, 40, 19, 6, new Color32(78, 149, 165, 255));
            Rect(t, 28, 42, 12, 3, new Color32(159, 242, 231, 255));
            Rect(t, 12, 24, 8, 13, Ink);
            Rect(t, 45, 27, 17, 8, Ink);
            Rect(t, 48, 29, 15, 4, new Color32(118, 143, 149, 255));
            Rect(t, 50, 30, 11, 2, new Color32(199, 255, 111, 255));
            Rect(t, 18, 24, 5, 8, new Color32(240, 255, 239, 255));
            return Finish(t);
        }

        private static Sprite MakeEnemy(EnemyKind kind)
        {
            var t = Texture(64, 64);
            Color32 body = EnemyTint(kind);

            Ellipse(t, 32, 10, kind == EnemyKind.Boss ? 25 : 20, 6, new Color32(4, 12, 18, 150));
            if (kind == EnemyKind.Runner)
            {
                Line(t, new Vector2(12, 10), new Vector2(28, 39), 9, Ink);
                Line(t, new Vector2(50, 9), new Vector2(35, 39), 9, Ink);
                Line(t, new Vector2(14, 11), new Vector2(28, 38), 5, body);
                Line(t, new Vector2(48, 11), new Vector2(35, 38), 5, body);
            }
            if (kind == EnemyKind.Boss)
            {
                for (int i = 0; i < 8; i++)
                {
                    float angle = i * Mathf.PI * 2f / 8f;
                    Line(t, new Vector2(32, 33), new Vector2(32 + Mathf.Cos(angle) * 29, 33 + Mathf.Sin(angle) * 29), 6, Ink);
                }
            }
            Circle(t, 32, 33, kind == EnemyKind.Brute || kind == EnemyKind.Boss ? 27 : 23, Ink);
            Circle(t, 32, 34, kind == EnemyKind.Brute || kind == EnemyKind.Boss ? 23 : 19, body);
            Circle(t, 24, 40, 5, Bone);
            Circle(t, 41, 40, 5, Bone);
            Circle(t, 25, 40, 2, Ink);
            Circle(t, 40, 40, 2, Ink);
            if (kind == EnemyKind.Spitter)
            {
                Circle(t, 32, 26, 9, Ink);
                Circle(t, 32, 26, 5, new Color32(196, 255, 85, 255));
                Circle(t, 19, 22, 3, new Color32(221, 255, 113, 255));
            }
            else
            {
                Rect(t, 23, 23, 20, 5, Ink);
                Rect(t, 27, 23, 3, 4, Bone);
                Rect(t, 36, 23, 3, 4, Bone);
            }
            Circle(t, 20, 50, 3, new Color32(222, 255, 127, 210));
            return Finish(t);
        }

        private static Sprite MakeProjectile(int team)
        {
            var t = Texture(24, 24);
            Color32 glow = team == 0 ? new Color32(144, 255, 224, 255) : new Color32(255, 100, 101, 255);
            Circle(t, 12, 12, 10, new Color32(glow.r, glow.g, glow.b, 45));
            Circle(t, 12, 12, 6, Ink);
            Circle(t, 12, 12, 4, glow);
            Rect(t, 11, 9, 3, 6, Bone);
            return Finish(t, 48);
        }

        private static Sprite MakePlayerProjectile(WeaponId weapon)
        {
            Color32 glow = Balance.Weapon((int)weapon).ProjectileTint;
            var t = Texture(24, 24);
            switch (weapon)
            {
                case WeaponId.Scattergun:
                    // 小型圆形霰弹，视觉上与单发步枪弹丸区分。
                    Circle(t, 12, 12, 8, new Color32(glow.r, glow.g, glow.b, 40));
                    Circle(t, 12, 12, 5, Ink);
                    Circle(t, 12, 12, 3, glow);
                    Rect(t, 11, 11, 2, 2, Bone);
                    break;
                case WeaponId.Lancer:
                    // 横向长弹芯，实例化后按射击方向旋转。
                    Rect(t, 1, 9, 22, 6, Ink);
                    Rect(t, 3, 10, 18, 4, glow);
                    Rect(t, 2, 11, 20, 2, Bone);
                    Circle(t, 21, 12, 3, new Color32(glow.r, glow.g, glow.b, 90));
                    break;
                default:
                    Circle(t, 12, 12, 10, new Color32(glow.r, glow.g, glow.b, 45));
                    Circle(t, 12, 12, 6, Ink);
                    Circle(t, 12, 12, 4, glow);
                    Rect(t, 11, 9, 3, 6, Bone);
                    break;
            }
            return Finish(t, 48);
        }

        private static Sprite MakePickup(PickupKind kind)
        {
            var t = Texture(32, 32);
            Color32 color = kind == PickupKind.Xp ? new Color32(93, 241, 200, 255) :
                kind == PickupKind.Sample ? new Color32(255, 210, 77, 255) : new Color32(255, 105, 121, 255);
            Line(t, new Vector2(16, 2), new Vector2(29, 16), 5, Ink);
            Line(t, new Vector2(29, 16), new Vector2(16, 29), 5, Ink);
            Line(t, new Vector2(16, 29), new Vector2(3, 16), 5, Ink);
            Line(t, new Vector2(3, 16), new Vector2(16, 2), 5, Ink);
            Circle(t, 16, 16, 9, color);
            Circle(t, 13, 20, 3, Bone);
            if (kind == PickupKind.Medkit)
            {
                Rect(t, 13, 9, 6, 14, Bone);
                Rect(t, 9, 13, 14, 6, Bone);
            }
            return Finish(t, 48);
        }

        private static Sprite MakeHazard()
        {
            var t = Texture(128, 128);
            Circle(t, 64, 64, 60, new Color32(19, 42, 35, 190));
            Circle(t, 64, 64, 54, new Color32(91, 142, 51, 160));
            Circle(t, 64, 64, 47, new Color32(137, 190, 55, 115));
            Circle(t, 40, 76, 10, new Color32(199, 244, 95, 150));
            Circle(t, 83, 48, 7, new Color32(199, 244, 95, 150));
            Circle(t, 79, 87, 5, new Color32(199, 244, 95, 150));
            return Finish(t, 64);
        }

        // 32×32 像素图标：每个升级一个独立轮廓，白色主体 + 骨白高光，由卡面按稀有度着色。
        private static Sprite MakeUpgradeIcon(UpgradeId id)
        {
            var t = Texture(32, 32);
            Circle(t, 16, 16, 15, new Color32(9, 20, 29, 170));
            switch (id)
            {
                case UpgradeId.Damage:
                    // 单发子弹（弹头朝上）
                    Rect(t, 12, 11, 8, 13, Color.white);
                    Circle(t, 16, 11, 4, Color.white);
                    Rect(t, 12, 22, 8, 3, Bone);
                    break;
                case UpgradeId.FireRate:
                    // 闪电
                    Line(t, new Vector2(18, 3), new Vector2(11, 17), 4, Color.white);
                    Line(t, new Vector2(11, 17), new Vector2(16, 17), 4, Color.white);
                    Line(t, new Vector2(14, 29), new Vector2(21, 15), 4, Color.white);
                    Line(t, new Vector2(21, 15), new Vector2(16, 15), 4, Color.white);
                    break;
                case UpgradeId.MoveSpeed:
                    // 双箭头
                    Line(t, new Vector2(8, 8), new Vector2(15, 16), 4, Color.white);
                    Line(t, new Vector2(15, 16), new Vector2(8, 24), 4, Color.white);
                    Line(t, new Vector2(17, 8), new Vector2(24, 16), 4, Color.white);
                    Line(t, new Vector2(24, 16), new Vector2(17, 24), 4, Color.white);
                    break;
                case UpgradeId.MaxHealth:
                    // 盾牌
                    Ellipse(t, 16, 13, 10, 9, Color.white);
                    Rect(t, 6, 13, 20, 7, Color.white);
                    Triangle(t, new Vector2(6, 19), new Vector2(26, 19), new Vector2(16, 29), Color.white);
                    Circle(t, 16, 14, 3, Ink);
                    break;
                case UpgradeId.Multishot:
                    // 一分为三
                    Line(t, new Vector2(5, 16), new Vector2(13, 16), 5, Color.white);
                    Line(t, new Vector2(13, 16), new Vector2(26, 5), 3, Color.white);
                    Line(t, new Vector2(13, 16), new Vector2(27, 16), 3, Color.white);
                    Line(t, new Vector2(13, 16), new Vector2(26, 27), 3, Color.white);
                    break;
                case UpgradeId.Pierce:
                    // 箭穿环
                    Ring(t, 16, 16, 9, 3, Color.white);
                    Line(t, new Vector2(3, 16), new Vector2(29, 16), 3, Color.white);
                    Line(t, new Vector2(22, 10), new Vector2(29, 16), 3, Color.white);
                    Line(t, new Vector2(22, 22), new Vector2(29, 16), 3, Color.white);
                    break;
                case UpgradeId.Range:
                    // 准星
                    Ring(t, 16, 16, 10, 3, Color.white);
                    Rect(t, 15, 2, 2, 7, Color.white);
                    Rect(t, 15, 23, 2, 7, Color.white);
                    Rect(t, 2, 15, 7, 2, Color.white);
                    Rect(t, 23, 15, 7, 2, Color.white);
                    Circle(t, 16, 16, 2, Color.white);
                    break;
                case UpgradeId.Armor:
                    // 六边形护板
                    for (int i = 0; i < 6; i++)
                    {
                        float from = Mathf.PI / 6f + i * Mathf.PI / 3f;
                        float to = Mathf.PI / 6f + (i + 1) * Mathf.PI / 3f;
                        Line(t, new Vector2(16 + Mathf.Cos(from) * 11, 16 + Mathf.Sin(from) * 11),
                            new Vector2(16 + Mathf.Cos(to) * 11, 16 + Mathf.Sin(to) * 11), 3, Color.white);
                    }
                    Circle(t, 16, 16, 4, Color.white);
                    break;
                case UpgradeId.Regeneration:
                    // 心 + 十字
                    Ellipse(t, 12, 12, 6, 6, Color.white);
                    Ellipse(t, 20, 12, 6, 6, Color.white);
                    Triangle(t, new Vector2(6, 14), new Vector2(26, 14), new Vector2(16, 28), Color.white);
                    Rect(t, 14, 11, 4, 10, Ink);
                    Rect(t, 11, 14, 10, 4, Ink);
                    break;
                case UpgradeId.Magnet:
                    // 马蹄磁铁
                    Rect(t, 8, 6, 6, 15, Color.white);
                    Rect(t, 18, 6, 6, 15, Color.white);
                    Rect(t, 8, 15, 16, 6, Color.white);
                    Rect(t, 8, 3, 6, 4, Bone);
                    Rect(t, 18, 3, 6, 4, Bone);
                    break;
                case UpgradeId.Crit:
                    // 四芒星
                    Line(t, new Vector2(16, 3), new Vector2(16, 29), 3, Color.white);
                    Line(t, new Vector2(3, 16), new Vector2(29, 16), 3, Color.white);
                    Line(t, new Vector2(9, 9), new Vector2(23, 23), 2, Color.white);
                    Line(t, new Vector2(23, 9), new Vector2(9, 23), 2, Color.white);
                    Circle(t, 16, 16, 4, Color.white);
                    break;
                case UpgradeId.ProjectileSpeed:
                    // 长弹 + 速度线
                    Rect(t, 3, 14, 22, 4, Color.white);
                    Triangle(t, new Vector2(24, 9), new Vector2(24, 23), new Vector2(31, 16), Color.white);
                    Rect(t, 2, 7, 12, 2, Bone);
                    Rect(t, 2, 23, 12, 2, Bone);
                    break;
                case UpgradeId.EliteHunter:
                    // 骷髅准星
                    Ring(t, 16, 15, 10, 3, Color.white);
                    Circle(t, 16, 14, 6, Color.white);
                    Circle(t, 13, 13, 2, Ink);
                    Circle(t, 19, 13, 2, Ink);
                    Rect(t, 12, 20, 8, 5, Bone);
                    Rect(t, 15, 26, 2, 5, Color.white);
                    break;
                case UpgradeId.Scavenger:
                    // 样本瓶 + 回收箭头
                    Rect(t, 11, 9, 10, 16, Color.white);
                    Rect(t, 13, 5, 6, 5, Bone);
                    Rect(t, 13, 14, 6, 7, Ink);
                    Line(t, new Vector2(4, 9), new Vector2(7, 4), 2, Color.white);
                    Line(t, new Vector2(7, 4), new Vector2(12, 5), 2, Color.white);
                    Line(t, new Vector2(25, 24), new Vector2(21, 28), 2, Color.white);
                    Line(t, new Vector2(21, 28), new Vector2(16, 27), 2, Color.white);
                    break;
                case UpgradeId.FieldMedic:
                    // 医疗包
                    Rect(t, 4, 9, 24, 18, Color.white);
                    Rect(t, 11, 4, 10, 6, Bone);
                    Rect(t, 14, 12, 4, 12, Ink);
                    Rect(t, 10, 16, 12, 4, Ink);
                    break;
                case UpgradeId.Adrenaline:
                    // 心脏与爆发闪电
                    Ellipse(t, 11, 12, 7, 7, Color.white);
                    Ellipse(t, 21, 12, 7, 7, Color.white);
                    Triangle(t, new Vector2(4, 14), new Vector2(28, 14), new Vector2(16, 29), Color.white);
                    Line(t, new Vector2(18, 5), new Vector2(12, 16), 3, Ink);
                    Line(t, new Vector2(12, 16), new Vector2(18, 16), 3, Ink);
                    Line(t, new Vector2(16, 25), new Vector2(22, 13), 3, Ink);
                    break;
            }
            return Finish(t, 64);
        }

        private static Sprite MakeArena()
        {
            const int width = 512;
            const int height = 352;
            var t = Texture(width, height);
            var random = new System.Random(7319);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool checker = ((x / 32) + (y / 32)) % 2 == 0;
                    Color32 color = checker ? new Color32(29, 55, 60, 255) : new Color32(27, 51, 56, 255);
                    if (x % 32 == 0 || y % 32 == 0)
                    {
                        color = new Color32(34, 62, 66, 255);
                    }
                    t.SetPixel(x, y, color);
                }
            }
            for (int i = 0; i < 5000; i++)
            {
                int x = random.Next(4, width - 4);
                int y = random.Next(4, height - 4);
                t.SetPixel(x, y, random.Next(2) == 0 ? new Color32(48, 75, 72, 255) : new Color32(19, 43, 49, 255));
            }
            Rect(t, 0, 0, width, 7, new Color32(107, 125, 90, 255));
            Rect(t, 0, height - 7, width, 7, new Color32(107, 125, 90, 255));
            Rect(t, 0, 0, 7, height, new Color32(107, 125, 90, 255));
            Rect(t, width - 7, 0, 7, height, new Color32(107, 125, 90, 255));
            for (int x = 16; x < width; x += 64)
            {
                Rect(t, x, 2, 24, 3, new Color32(204, 214, 104, 255));
                Rect(t, x, height - 5, 24, 3, new Color32(204, 214, 104, 255));
            }
            return Finish(t, 16);
        }
    }
}
