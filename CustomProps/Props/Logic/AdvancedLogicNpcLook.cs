using UnityEngine;

internal sealed class AdvancedLogicNpcLook
{
    private const float FacingTolerance = 0.0001f;
    private static readonly Dictionary<BodyScript, AdvancedLogicNpcLook> locks = new();
    private static readonly List<BodyScript> expired = new();

    private readonly bool angle;
    private readonly Func<AdvancedLogicValue>? follow;
    private readonly (float Duration, CameraCurve Curve) transition;
    private readonly float startedAt;
    private readonly float startHeading;
    private float targetHeading;
    private Vector2 value;

    private AdvancedLogicNpcLook(BodyScript body, Vector2 value, bool angle, Func<AdvancedLogicValue>? follow,
        (float Duration, CameraCurve Curve) transition)
    {
        this.value = value;
        this.angle = angle;
        this.follow = follow;
        this.transition = transition;
        if (transition.Duration <= 0) return;
        startedAt = Time.fixedTime;
        var forward = body.limbs.Count != 0 && body.limbs[0] != null ? (Vector2)body.limbs[0].transform.right : Vector2.right;
        startHeading = Heading(body.isRight ? forward : -forward);
        targetHeading = startHeading;
    }

    internal static void LockPoint(BodyScript body, Vector2 point, Func<AdvancedLogicValue>? follow,
        (float Duration, CameraCurve Curve) transition = default)
    {
        if (!ValidPoint(point)) throw new InvalidOperationException("LookAt requires a finite world position within ±100000.");
        locks[body] = new AdvancedLogicNpcLook(body, point, false, follow, transition);
    }

    internal static void LockAngle(BodyScript body, double degrees, (float Duration, CameraCurve Curve) transition = default)
    {
        if (double.IsNaN(degrees) || double.IsInfinity(degrees))
            throw new InvalidOperationException("LookAtAngle requires a finite angle in degrees.");
        var direction = Direction((float)(degrees % 360));
        locks[body] = new AdvancedLogicNpcLook(body, direction, true, null, transition);
    }

    internal static void Unlock(BodyScript body) => locks.Remove(body);

    internal static void Clear() => locks.Clear();

    internal static void Refresh()
    {
        foreach (var pair in locks)
        {
            if (!pair.Key || !pair.Key.isAlive || pair.Key.isPlayer) expired.Add(pair.Key);
            else pair.Value.RefreshPoint();
        }
        foreach (var body in expired) locks.Remove(body);
        expired.Clear();
    }

    private void RefreshPoint()
    {
        if (follow == null) return;
        try
        {
            var current = follow();
            if (current.Type == AdvancedLogicType.Vector2 && ValidPoint(current.Vector))
                value = current.Vector;
        }
        catch (Exception error) when (error is InvalidOperationException or ArithmeticException) { }
    }

    internal static bool? CanTurn(BodyScript body) =>
        Find(body) is { } look ? body.isRight != look.FacesRight(body, look.SmoothDirection(body)) : null;

    internal static (bool Enabled, Vector2 Point)? Apply(BodyScript body)
    {
        if (Find(body) is not { } look || !body.IsConsc() || body.limbs.Count == 0) return null;
        var head = body.limbs[0]?.rb;
        if (head == null)
            return null;
        var smoothed = look.SmoothDirection(body);
        if (body.isRight != look.FacesRight(body, smoothed)) body.SwitchDir(true);
        var previous = (body.customLook, body.customLookPos);
        body.customLook = true;
        body.customLookPos = look.PointFor(head.position, body.isRight, smoothed);
        return previous;
    }

    private Vector2 PointFor(Vector2 head, bool right, Vector2? smoothed)
    {
        var offset = smoothed is { } direction ? direction * 10f : angle ? value * 10f : value - head;
        if (Mathf.Abs(offset.x) <= FacingTolerance) offset.x = right ? 0.01f : -0.01f;
        return head + offset;
    }

    private bool FacesRight(BodyScript body, Vector2? smoothed)
    {
        var x = smoothed?.x ?? (angle ? value.x : value.x - body.transform.position.x);
        return Mathf.Abs(x) <= FacingTolerance ? body.isRight : x > 0;
    }

    private Vector2? SmoothDirection(BodyScript body)
    {
        if (transition.Duration <= 0) return null;
        var elapsed = Time.fixedTime - startedAt;
        if (elapsed >= transition.Duration) return null;
        var head = body.limbs.Count != 0 ? body.limbs[0]?.rb : null;
        var goal = angle ? value : value - (head == null ? (Vector2)body.transform.position : head.position);
        if (goal.sqrMagnitude > FacingTolerance * FacingTolerance)
            targetHeading += Mathf.DeltaAngle(targetHeading, Heading(goal));
        var progress = CameraTransition.Progress(elapsed, transition.Duration, transition.Curve);
        return Direction(Mathf.Lerp(startHeading, targetHeading, progress));
    }

    private static float Heading(Vector2 direction) => Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

    private static Vector2 Direction(float degrees)
    {
        var radians = degrees * Mathf.Deg2Rad;
        return new Vector2(Mathf.Cos(radians), Mathf.Sin(radians));
    }

    private static AdvancedLogicNpcLook? Find(BodyScript body) =>
        locks.TryGetValue(body, out var look) && LogicTickService.CanSimulate && body.isAlive && !body.isPlayer ? look : null;

    private static bool ValidPoint(Vector2 point) => Mathf.Abs(point.x) <= 100000 && Mathf.Abs(point.y) <= 100000;
}