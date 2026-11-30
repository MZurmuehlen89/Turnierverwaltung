namespace GuiTest.Framework;

/// <summary>Hands out short codes (<paramref name="prefix"/> plus two hex digits) for fields that must be unique in the
/// database but are too short for a random value: 256 random codes collide after a few uses. Codes are unique only
/// within one instance, so keep it static and use a fresh database per test run.</summary>
public sealed class CodeSequence(string prefix)
{
    private const int COUNT = 256;

    private int _used;

    public string Next()
    {
        int index = Interlocked.Increment(ref _used) - 1;
        return index < COUNT
            ? $"{prefix}{index:X2}"
            : throw new InvalidOperationException($"All {COUNT} codes with prefix '{prefix}' are used up.");
    }
}
