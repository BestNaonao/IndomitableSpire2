using Godot;
using IndomitableSpire2.IndomitableSpire2Code.Powers;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Settings;
using MegaCrit.Sts2.Core.TestSupport;

namespace IndomitableSpire2.IndomitableSpire2Code.Nodes.Vfx.Powers;

public partial class NShieldVfx : Node2D
{
    private const string ScenePath = "res://IndomitableSpire2/scenes/vfx/powers/shield/vfx_shield_idle.tscn";
    // 图片 hudun01.png 中的可见边缘半径，星星效果的发射半径共享该参数。
    private const float RimRadius = 105f;
    // 扩大半径的像素数，负值表示缩小。
    private const float Margin = 15f;
    private const double TransitionSeconds = 0.5;
    
    private static double TransitionDuration => SaveManager.Instance.PrefsSave.FastMode switch
    {
        FastModeType.Fast => TransitionSeconds / 2,
        FastModeType.Instant => 0,
        _ => TransitionSeconds
    };
    
    private NCreature? _target;
    private NHealthBar? _healthBar;
    private readonly Vector2[] _previousCorners = new Vector2[8]; // 用于缓存上一帧计算出的角点坐标
    private int _previousCount; // 上一帧的有效角点数
    private ShieldPower? _power;
    private CpuParticles2D _stars = null!; // 缓存粒子节点
    private Tween? _transition; // 缓存当前的 Tween 动画对象，用于在需要时提前终止（Kill）。
    private bool _dismissing; // 防重入标志位，防止 Dismiss 被多次调用导致动画冲突或重复销毁。
    
    public static NShieldVfx? Create(Creature owner)
    {
        if (TestMode.IsOn || NCombatRoom.Instance?.GetCreatureNode(owner) is not { } target
            || owner.GetPower<ShieldPower>() is not { } power)
            return null;
        // 重获护盾时由新实例接管，旧实例立即销毁，不等待淡出延迟。
        foreach (var previous in target.GetChildren().OfType<NShieldVfx>())
            previous.Finish();
        var vfx = PreloadManager.Cache.GetScene(ScenePath).Instantiate<NShieldVfx>();
        vfx._power = power;
        target.AddChildSafely(vfx);
        target.MoveChildSafely(vfx, 1); // 确保护盾渲染在生物本体之上
        return vfx;
    }
    
    public override void _Ready()
    {
        _target = GetParent() as NCreature;
        if (_target == null || _power == null || _dismissing)
        {
            SetProcess(false);
            return;
        }
        _healthBar = _target.GetNodeOrNull<NHealthBar>("HealthBar/HealthBar");
        _target.Entity.Died += OnOwnerDied; // 订阅目标死亡事件，确保在这些情况下特效能被及时清理。
        CombatManager.Instance.CombatEnded += OnCombatEnded; // 订阅战斗结束事件
        FitToTarget();
        var artwork = GetNode<Node2D>("Artwork");
        _stars = artwork.GetNode<CpuParticles2D>("RimStars");
        _power.DisplayAmountChanged += UpdateStars; // 护盾能力减少时更新星星的数量
        // PowerCmd 在 Removed 与 AfterRemoved 之间可能等待；在层数实际移除时开始淡出。
        _power.Removed += Dismiss;
        UpdateStars(); // 初始化星星数量
        var duration = TransitionDuration;
        if (duration <= 0) return;
        artwork.Scale = Vector2.One * 0.5f;
        _transition = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out); // 三次缓出过渡
        _transition.TweenProperty(artwork, "scale", Vector2.One, duration); // 平滑地从 50% 缓出放大到 100%
    }
    
    public override void _Process(double delta) => FitToTarget();
    
    public override void _ExitTree()
    {
        if (_power != null)
        {
            _power.DisplayAmountChanged -= UpdateStars;
            _power.Removed -= Dismiss;
        }
        if (_target == null) return;
        _target.Entity.Died -= OnOwnerDied;
        CombatManager.Instance.CombatEnded -= OnCombatEnded;
    }
    
    public void Dismiss()
    {
        if (_dismissing) return; // 防重入保护
        _dismissing = true;
        _transition?.Kill(); // 正在播放入场动画，则立刻终止它
        var duration = TransitionDuration;
        if (!IsInsideTree() || duration == 0)
        {
            Finish(); // 不在场景树中或者即时模式下，立刻销毁
            return;
        }
        _transition = CreateTween().SetTrans(Tween.TransitionType.Cubic).SetEase(Tween.EaseType.Out); // 三次缓出过渡
        _transition.TweenProperty(this, "modulate:a", 0f, duration); // 整体透明度平滑降低至 0
        _transition.TweenCallback(Callable.From(Finish)); // 动画结束后调用 Finish
    }
    
    private void Finish()
    {
        _dismissing = true;
        Hide();
        SetProcess(false);
        this.QueueFreeSafely();
    }
    
    private void UpdateStars()
    {
        // 层数归零时保留最后一批星芒，随盾面一起淡出。
        if (_dismissing || _power is not { Amount: > 0 } power) return;
        var count = Math.Max(1, (int)Math.Ceiling(10 * Math.Log10(power.Amount)));
        if (_stars.Amount == count) return; // 数量未变则跳过
        _stars.Amount = count;
        _stars.Restart(); // 重新预热一个粒子周期，让新的星群立即可见。
    }
    
    private void OnOwnerDied(Creature owner) => Dismiss();
    
    private void OnCombatEnded(CombatRoom room) => Dismiss();
    
    /// <summary>目标适配的核心方法，能够随着目标的边界和血条的尺寸变化。</summary>
    private void FitToTarget()
    {
        if (_target?.Visuals.Bounds is not { } bounds) return; // 目标或视觉边界为空时，直接返回避免无效技术
        // 在栈上分配一个包含 8 个 Vector2 的内存块，方法返回后自动释放，减少 GC 压力，适合短生命周期的小数据
        Span<Vector2> corners = stackalloc Vector2[8];
        WriteCorners(bounds, corners); // 视觉边界的四角写入 corners 的前四个位置
        if (_healthBar?.HpBarContainer is { } hpBar)
            WriteCorners(hpBar, corners[4..]); // 血条的四角写入 corners 的后四个位置
        else
            corners = corners[..4]; // 没有血条时截断为前四个位置
        // 性能优化：如果角点数量和坐标未发生变化，则跳过后续昂贵的几何计算。
        if (_previousCount == corners.Length && corners.SequenceEqual(_previousCorners.AsSpan(0, _previousCount)))
            return;
        corners.CopyTo(_previousCorners); // 拷贝缓存
        _previousCount = corners.Length;
        var (center, radius) = MinimumEnclosingCircle(corners); // 计算能够包裹住所有角点的最小外接圆，返回圆心坐标和半径。
        var scale = Mathf.Max(0f, radius + Margin) / RimRadius; // 计算带边缘扩展的缩放
        // 应用全局变换，X 轴和 Y 轴按 scale 缩放，原点平移到外接圆圆心
        GlobalTransform = new Transform2D(new Vector2(scale, 0), new Vector2(0, scale), center);
    }
    
    // 将指定矩形的四个顶点的全局坐标写入数组
    private static void WriteCorners(Control rect, Span<Vector2> corners)
    {
        var transform = rect.GetGlobalTransform(); // 全局变换
        var size = rect.Size;
        corners[0] = transform.Origin; // 左上角
        corners[1] = transform * new Vector2(size.X, 0); // 右上角
        corners[2] = transform * new Vector2(0, size.Y); // 左下角
        corners[3] = transform * size; // 右下角
    }
    
    /// <summary>最小外接圆算法。一条直径的两点或者圆弧上的三点确定一个圆，枚举所有这类组合，时间复杂度 O(n⁴)，仅适合小规模点集合。</summary>
    private static (Vector2 Center, float Radius) MinimumEnclosingCircle(ReadOnlySpan<Vector2> points)
    {
        var center = points[0];
        var radiusSquared = float.PositiveInfinity; // 使用平方距离以减少开平方的开销
        for (var i = 0; i < points.Length; i++)
        {
            var a = points[i];
            for (var j = i + 1; j < points.Length; j++)
            {
                var u = points[j] - a;
                Consider(a + u * 0.5f, points, ref center, ref radiusSquared);
                for (var k = j + 1; k < points.Length; k++)
                {
                    var v = points[k] - a;
                    var denominator = 2f * u.Cross(v); // Cross 是两向量叉乘的绝对值，作为分母
                    if (Mathf.IsZeroApprox(denominator)) continue; // 分母约为 0，即三点共线则跳过
                    var offset = (u.LengthSquared() * new Vector2(v.Y, -v.X)
                                  + v.LengthSquared() * new Vector2(-u.Y, u.X)) / denominator; // 解析几何中三角形外心的向量公式
                    Consider(a + offset, points, ref center, ref radiusSquared);
                }
            }
        }
        return (center, Mathf.Sqrt(radiusSquared)); // 返回最优圆心和半径
    }
    
    /// <summary>候选圆心验证方法</summary>
    private static void Consider(Vector2 candidate, ReadOnlySpan<Vector2> points, ref Vector2 center, ref float radiusSquared)
    {
        var farthest = 0f;
        foreach (var point in points)
        {
            farthest = Mathf.Max(farthest, candidate.DistanceSquaredTo(point)); // 候选圆心到点集中一点的平方距离
            if (farthest >= radiusSquared) return; // 剪枝优化：存在一个点的距离大于最小圆半径
        }
        center = candidate;
        radiusSquared = farthest; // 赋值候选圆心到点集各点的最大距离平方
    }
}