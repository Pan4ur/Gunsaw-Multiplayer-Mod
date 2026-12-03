using UnityEngine;

internal sealed class AdvancedLogicNpcMovement : MonoBehaviour
{
    private AIScript? controller;
    private BodyScript? body;
    private float destinationX;
    private bool resumeAi;
    private bool aiAllowed = true;

    internal static bool AllowsAi(BodyScript body)
    {
        var movement = body.GetComponent<AdvancedLogicNpcMovement>();
        return movement == null || movement.aiAllowed && movement.controller == null;
    }

    internal void SetAi(AIScript ai, bool value)
    {
        Release();
        aiAllowed = value;
        ai.enabled = value;
        if (!value) ai.body.CurrentState = BodyScript.EntityState.Idle;
    }

    internal void Move(AIScript ai, float x)
    {
        if (controller != ai)
        {
            Release();
            controller = ai;
            body = ai.body;
            resumeAi = ai.enabled;
            ai.enabled = false;
        }
        destinationX = x;
        enabled = true;
    }

    internal void Release()
    {
        if (controller != null) controller.enabled = resumeAi;
        controller = null;
        body = null;
        enabled = false;
    }

    private void FixedUpdate()
    {
        if (!LogicTickService.CanSimulate || controller == null || body == null || !body.isAlive)
        {
            Release();
            return;
        }
        if (!body.IsConsc()) return;
        var distance = destinationX - body.transform.position.x;
        body.CurrentState = distance > 0.3f ? BodyScript.EntityState.MoveRight
            : distance < -0.3f ? BodyScript.EntityState.MoveLeft : BodyScript.EntityState.Idle;
        if (body.CurrentState == BodyScript.EntityState.Idle) enabled = false;
    }

    private void OnDestroy() => Release();
}
