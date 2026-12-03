internal static class CustomPropBootstrap
{
    private static bool inited;

    internal static void EnsureRegistered()
    {
        if (inited) return;
        inited = true;

        CustomPropRegistry.Register(new NpcSpawnerPropDefinition());
        CustomPropRegistry.Register(new RandomIdRouterPropDefinition());
        CustomPropRegistry.Register(new HubDefinition());
        CustomPropRegistry.Register(new ArsenalPropDefinition());
        CustomPropRegistry.Register(new MedicalStationPropDefinition());
        CustomPropRegistry.Register(new AmmoBoxPropDefinition());
        CustomPropRegistry.Register(new NoPvpZoneDefinition());
        CustomPropRegistry.Register(new PlayerDetectorDefinition());
        CustomPropRegistry.Register(new ActivateOnStartDefinition());
        CustomPropRegistry.Register(new RestartLevelDefinition());
        CustomPropRegistry.Register(new MessageDefinition());
        CustomPropRegistry.Register(new MapGameRuleDefinition());
        CustomPropRegistry.Register(new CustomGameModeDefinition());
        CustomPropRegistry.Register(new ConstantGateDefinition());
        CustomPropRegistry.Register(new ClockSignalDefinition());
        CustomPropRegistry.Register(new NotGateDefinition());
        CustomPropRegistry.Register(new AndGateDefinition());
        CustomPropRegistry.Register(new OrGateDefinition());
        CustomPropRegistry.Register(new XorGateDefinition());
        CustomPropRegistry.Register(new XnorGateDefinition());
        CustomPropRegistry.Register(new NandGateDefinition());
        CustomPropRegistry.Register(new NorGateDefinition());
        CustomPropRegistry.Register(new EdgeDetectorDefinition());
        CustomPropRegistry.Register(new DFlipFlopDefinition());
        CustomPropRegistry.Register(new TFlipFlopDefinition());
        CustomPropRegistry.Register(new SrLatchDefinition());
        CustomPropRegistry.Register(new JkFlipFlopDefinition());
        CustomPropRegistry.Register(new LampColorChangerDefinition());
        CustomPropRegistry.Register(new LampIntensityChangerDefinition());
        foreach (AdvancedLogicKind kind in Enum.GetValues(typeof(AdvancedLogicKind)))
            CustomPropRegistry.Register(new AdvancedLogicDefinition(kind));
    }
}
