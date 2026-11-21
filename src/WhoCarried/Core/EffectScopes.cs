namespace WhoCarried.Core;

public sealed class EffectScopes
{
    private readonly AsyncLocal<Frame?> _effects = new(), _damages = new(), _kills = new();
    private int _fight;

    private static readonly string[] TurnBoundaries =
        { "TurnStart", "TurnEnd", "EnergyReset", "BlockCleared", "BeforeHandDraw", "BeforeCombatStart" };

    public sealed class Frame
    {
        private readonly int _fight;
        private Task? _task;
        private volatile bool _running = true;

        internal Frame(object? source, Frame? previous, int fight)
        {
            Source = source;
            Previous = previous;
            _fight = fight;
        }

        public object? Source { get; }

        internal Frame? Previous { get; }

        internal bool ActiveIn(int fight) => _fight == fight && (_running || _task is { IsCompleted: false });

        internal void Returned(Task? task)
        {
            _task = task;
            _running = false;
        }
    }

    public object? Effect => Active(_effects.Value);

    public object? DamageSource => Active(_damages.Value);

    public static bool IsTurnBoundaryHook(string name) => TurnBoundaries.Any(part => name.Contains(part, StringComparison.Ordinal));

    public Frame EnterEffect(object effect) => _effects.Value = new Frame(effect, _effects.Value, Fight);

    public void LeaveEffect(Frame? frame, Task? returned) => Leave(_effects, frame, returned);

    public Frame EnterDamage() => _damages.Value = new Frame(Effect, _damages.Value, Fight);

    public void LeaveDamage(Frame? frame, Task? returned) => Leave(_damages, frame, returned);

    public Frame EnterKill(out object? effect)
    {
        bool nested = _kills.Value is { } outer && outer.ActiveIn(Fight);
        effect = nested ? null : Effect;
        return _kills.Value = new Frame(effect, _kills.Value, Fight);
    }

    public void LeaveKill(Frame? frame, Task? returned) => Leave(_kills, frame, returned);

    public void NewFight() => Interlocked.Increment(ref _fight);

    private int Fight => Volatile.Read(ref _fight);

    private object? Active(Frame? top) => top != null && top.ActiveIn(Fight) ? top.Source : null;

    private static void Leave(AsyncLocal<Frame?> scope, Frame? frame, Task? returned)
    {
        if (frame == null) return;
        frame.Returned(returned);
        scope.Value = frame.Previous;
    }
}
