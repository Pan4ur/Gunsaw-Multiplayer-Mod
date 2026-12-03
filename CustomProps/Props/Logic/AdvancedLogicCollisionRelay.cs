using UnityEngine;

internal sealed class AdvancedLogicCollisionRelay : MonoBehaviour
{
    private AdvancedLogicRuntime? runtime;
    private AdvancedLogicUnityWorld? world;
    private AdvancedLogicValue subject;

    internal void Configure(AdvancedLogicRuntime runtime, AdvancedLogicUnityWorld world, AdvancedLogicValue subject)
    {
        this.runtime = runtime;
        this.world = world;
        this.subject = subject;
    }

    private void OnCollisionEnter2D(Collision2D collision) => Publish("ENTER", collision);
    private void OnCollisionExit2D(Collision2D collision) => Publish("EXIT", collision);

    private void Publish(string operation, Collision2D collision)
    {
        if (!enabled || !LogicTickService.CanSimulate || runtime == null || world == null || !runtime.HasCollisionEvent(operation))
            return;
        var target = world.CaptureCollider(collision.collider).ConvertTo(AdvancedLogicType.EntityRef);
        runtime.QueueCollisionEvent(operation, subject, target);
    }

    private void OnDestroy() => world?.StopObservingCollisions(this);
}
