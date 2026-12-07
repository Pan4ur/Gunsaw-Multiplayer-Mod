using Input = AdvancedLogicGameOperations.Input;

internal static class AdvancedLogicPlayerOperations
{
    internal readonly struct Definition(AdvancedPlayerOperation operation, Input[] inputs, bool needsLivingBody = true)
    {
        internal readonly AdvancedPlayerOperation Operation = operation;
        internal readonly Input[] Inputs = inputs;
        internal readonly bool NeedsLivingBody = needsLivingBody;
    }

    private static readonly Input player = new("Player", AdvancedLogicType.PlayerRef);
    private static readonly Input weapon = new("Weapon", AdvancedLogicType.String);
    private static readonly Input item = new("Item", AdvancedLogicType.String);
    private static readonly Input count = new("Amount", AdvancedLogicType.Integer);
    private static readonly Input health = new("Health", AdvancedLogicType.Float);
    private static readonly Input damage = new("Damage", AdvancedLogicType.Float);

    internal static readonly Definition[] Definitions =
    [
        new(AdvancedPlayerOperation.Damage, [player, damage, new Input("Damage details", "PlayerRef, body part, Dictionary or Null", null, optional: true)]),
        new(AdvancedPlayerOperation.Heal, [player, health]),
        new(AdvancedPlayerOperation.Kill, [player, new Input("Kill details", "PlayerRef, cause, Dictionary or Null", null, optional: true)]),
        new(AdvancedPlayerOperation.GiveWeapon, [player, weapon]),
        new(AdvancedPlayerOperation.RemoveWeapon, [player, weapon]),
        new(AdvancedPlayerOperation.ClearInventory, [player]),
        new(AdvancedPlayerOperation.EquipWeapon, [player, weapon]),
        new(AdvancedPlayerOperation.SetAmmo, [player, weapon, count]),
        new(AdvancedPlayerOperation.SetLoadout, [player, new Input("Loadout", AdvancedLogicType.Array)]),
        new(AdvancedPlayerOperation.SetHealth, [player, health]),
        new(AdvancedPlayerOperation.ApplyImpulse, [player, new Input("Impulse", AdvancedLogicType.Vector2)]),
        new(AdvancedPlayerOperation.ExitVehicle, [player]),
        new(AdvancedPlayerOperation.ChangeSpecies, [player, new Input("Species", AdvancedLogicType.String)]),
        new(AdvancedPlayerOperation.Respawn, [player, new Input("Position", "Vector2 or Null", null)], needsLivingBody: false),
        new(AdvancedPlayerOperation.ChangeTeam, [player, new Input("Team", AdvancedLogicType.String)], needsLivingBody: false),
        new(AdvancedPlayerOperation.GiveItem, [player, item, count]),
        new(AdvancedPlayerOperation.RemoveItem, [player, item, count]),
        new(AdvancedPlayerOperation.SetConsciousness, [player, new Input("Conscious", AdvancedLogicType.Boolean)]),
        new(AdvancedPlayerOperation.ForceRelease, [player]),
        new(AdvancedPlayerOperation.SetLives, [player, new Input("Lives", AdvancedLogicType.Integer)], needsLivingBody: false),
        new(AdvancedPlayerOperation.SetModifier, [player, new Input("Modifier", AdvancedLogicType.String), new Input("Value", "Boolean or Float", null)]),
        new(AdvancedPlayerOperation.DamageBodyPart, [player, new Input("Body part", "Integer or String", null), damage]),
        new(AdvancedPlayerOperation.RestoreBody, [player]),
        new(AdvancedPlayerOperation.SetObserver, [player, new Input("Observer", AdvancedLogicType.Boolean)], needsLivingBody: false),
        new(AdvancedPlayerOperation.Teleport, [player, new Input("Position", AdvancedLogicType.Vector2), new Input("Reset velocity", AdvancedLogicType.Boolean)]),
        new(AdvancedPlayerOperation.SetVelocity, [player, new Input("Velocity", AdvancedLogicType.Vector2)]),
        new(AdvancedPlayerOperation.SetRotation, [player, new Input("Rotation", AdvancedLogicType.Float)]),
        new(AdvancedPlayerOperation.SetAngularVelocity, [player, new Input("Angular velocity", AdvancedLogicType.Float)])
    ];

    internal static Definition For(AdvancedPlayerOperation operation) => Definitions[(int)operation - 1];

    internal static bool RequiresLivingBody(AdvancedPlayerOperation operation, string? modifier) =>
        For(operation).NeedsLivingBody && (operation != AdvancedPlayerOperation.SetModifier || !string.Equals(modifier, nameof(AdvancedPlayerModifier.InputEnabled), StringComparison.OrdinalIgnoreCase));
}
