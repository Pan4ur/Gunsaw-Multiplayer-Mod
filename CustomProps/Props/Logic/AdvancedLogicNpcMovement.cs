using UnityEngine;

internal sealed class AdvancedLogicNpcMovement : MonoBehaviour
{
    private const float ArrivalTolerance = 0.3f;
    private static readonly Dictionary<BodyScript, AdvancedLogicNpcMovement> GuidedMovements = new();

    private AIScript? controller;
    private BodyScript? body;
    private float destinationX;
    private bool resumeAi;
    private bool aiAllowed = true;
    private bool guideWithAi;

    internal static bool AllowsAi(BodyScript body)
    {
        var movement = body.GetComponent<AdvancedLogicNpcMovement>();
        return movement == null || movement.aiAllowed && (movement.controller == null || movement.guideWithAi);
    }

    internal static void ApplyGuidance(BodyScript body)
    {
        if (GuidedMovements.Count > 0 && GuidedMovements.TryGetValue(body, out var movement))
            movement.UpdateMovement();
    }

    internal static bool IsGuided(BodyScript body) => GuidedMovements.ContainsKey(body);

    internal static bool CanTurn(BodyScript body)
    {
        if (!GuidedMovements.TryGetValue(body, out var movement)) return true;
        var distance = movement.destinationX - body.transform.position.x;
        return Mathf.Abs(distance) > ArrivalTolerance && body.isRight != (distance > 0f);
    }

    internal void SetAi(AIScript ai, bool value)
    {
        Release();
        aiAllowed = value;
        ai.enabled = value;
        if (!value) ai.body.CurrentState = BodyScript.EntityState.Idle;
    }

    internal void Move(AIScript ai, float x, bool keepAi = false)
    {
        if (controller != ai || guideWithAi != keepAi)
        {
            Release();
            controller = ai;
            body = ai.body;
            guideWithAi = keepAi;
            resumeAi = keepAi || ai.enabled;
            ai.enabled = keepAi;
            if (keepAi)
            {
                aiAllowed = true;
                GuidedMovements.Add(ai.body, this);
                LoadDistanceSystem.ApplyNpc(ai.body);
            }
        }
        destinationX = x;
        enabled = !keepAi;
    }

    internal void Release()
    {
        if (guideWithAi && body is not null) GuidedMovements.Remove(body);
        if (controller != null) controller.enabled = resumeAi;
        controller = null;
        body = null;
        guideWithAi = false;
        enabled = false;
    }

    private void FixedUpdate() => UpdateMovement();

    private void UpdateMovement()
    {
        if (!LogicTickService.CanSimulate || controller == null || body == null || !body.isAlive)
        {
            Release();
            return;
        }
        if (!body.IsConsc()) return;
        var distance = destinationX - body.transform.position.x;
        body.CurrentState = distance > ArrivalTolerance ? BodyScript.EntityState.MoveRight
            : distance < -ArrivalTolerance ? BodyScript.EntityState.MoveLeft : BodyScript.EntityState.Idle;
        if (body.CurrentState != BodyScript.EntityState.Idle)
        {
            if (guideWithAi && body.isRight != (distance > 0f)) body.SwitchDir(true);
            return;
        }
        if (guideWithAi) Release();
        else enabled = false;
    }

    private void OnDestroy() => Release();
}
