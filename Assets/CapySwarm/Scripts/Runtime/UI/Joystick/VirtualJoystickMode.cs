namespace CapySwarm.UI
{
    /// <summary>
    /// Joystick positioning mode. Explicit values are the persisted-int contract (JSON key
    /// <c>joystickMode</c>): never renumber an existing member. A third mode was removed
    /// end-to-end -- a persisted value outside this set normalizes to Dynamic on load
    /// (<see cref="CapySwarm.Services.SaveLogic.NormalizeJoystickMode"/>).
    /// </summary>
    public enum VirtualJoystickMode
    {
        Fixed = 0,
        Dynamic = 1,
    }
}
