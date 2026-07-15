public sealed class AbilityChoiceOverlayOptions
{
    public bool ShowRerollButton { get; init; }

    public static AbilityChoiceOverlayOptions Default { get; } = new();
    public static AbilityChoiceOverlayOptions DevWithReroll { get; } = new()
    {
        ShowRerollButton = true,
    };
}
