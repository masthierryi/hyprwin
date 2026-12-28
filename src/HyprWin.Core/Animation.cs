namespace HyprWin.Core;

/// <summary>A cubic bezier from 0,0 to 1,1, given by its two control points, as in CSS and Hyprland.</summary>
public sealed record Curve(double X1, double Y1, double X2, double Y2)
{
    /// <summary>Progress (y) at a moment in time (x), both 0 to 1. Progress may overshoot.</summary>
    public double At(double time)
    {
        if (time <= 0) return 0;
        if (time >= 1) return 1;
        static double Bezier(double a, double b, double s) => 3 * a * s * (1 - s) * (1 - s) + 3 * b * s * s * (1 - s) + s * s * s;
        double low = 0, high = 1;
        for (int i = 0; i < 20; i++) // x always grows with s, so halving finds it
        {
            double middle = (low + high) / 2;
            if (Bezier(X1, X2, middle) < time) low = middle;
            else high = middle;
        }
        return Bezier(Y1, Y2, (low + high) / 2);
    }
}

/// <param name="Duration">In milliseconds. For borderangle: one full turn.</param>
/// <param name="Slide">For workspaces: windows also move a little, instead of only fading.</param>
public sealed record Animation(bool Enabled, int Duration, Curve Curve, bool Slide = true, double StartScale = 1, bool Spring = false);

/// <summary>Closed-form unit-mass underdamped spring, with time in seconds.</summary>
public static class Spring
{
    public const int Duration = 540;

    public static (double Position, double Velocity) Sample(double from, double to, double velocity, double seconds)
    {
        const double decay = 24.21 / 2;
        double frequency = Math.Sqrt(238.12 - decay * decay);
        double offset = from - to;
        double impulse = (velocity + decay * offset) / frequency;
        var (sin, cos) = Math.SinCos(frequency * seconds);
        double envelope = Math.Exp(-decay * seconds);
        double value = offset * cos + impulse * sin;
        return (to + envelope * value, envelope * (frequency * (impulse * cos - offset * sin) - decay * value));
    }
}

/// <summary>One or more colours (0xRRGGBB) at an angle in degrees, clockwise, where 0 runs from left to right.</summary>
public sealed record Gradient(double Angle, params uint[] Colors)
{
    /// <summary>The colour at a position from 0 to 1.</summary>
    public uint At(double position)
    {
        double scaled = position * (Colors.Length - 1);
        int i = Math.Min((int)scaled, Math.Max(0, Colors.Length - 2));
        uint a = Colors[i], b = Colors[Math.Min(i + 1, Colors.Length - 1)];
        uint Mix(int shift) => (uint)Math.Round(double.Lerp(a >> shift & 0xFF, b >> shift & 0xFF, scaled - i)) << shift;
        return Mix(16) | Mix(8) | Mix(0);
    }

    public bool Equals(Gradient? other) => other is not null && Angle == other.Angle && Colors.SequenceEqual(other.Colors);
    public override int GetHashCode() => HashCode.Combine(Angle, Colors[0], Colors.Length);
}
