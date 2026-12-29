using System.Runtime.InteropServices;
using System;

namespace AppTrace;

internal static class Motion
{
	private const uint GetClientAreaAnimation = 0x1042;

	[DllImport("user32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool SystemParametersInfo(uint action, uint parameter, [MarshalAs(UnmanagedType.Bool)] out bool value, uint flags);

	public static readonly bool Enabled = ReadAnimationSetting();

	private static bool ReadAnimationSetting()
	{
		try
		{
			return !SystemParametersInfo(GetClientAreaAnimation, 0, out bool enabled, 0) || enabled;
		}
		catch
		{
			return true;
		}
	}

	public static float EaseOutCubic(float progress)
	{
		float inverse = 1f - progress;
		return 1f - inverse * inverse * inverse;
	}
}

// Analytic damped spring. Retaining velocity keeps interrupted transitions continuous.
internal sealed class SpringMotion
{
    public double Value { get; private set; }
    public double Velocity { get; private set; }
    public double Target { get; set; }

    public SpringMotion(double initial)
    {
        Value = Target = initial;
    }

    public void Snap()
    {
        Value = Target;
        Velocity = 0;
    }

    public bool Step(double seconds, double period, double damping)
    {
        if (seconds <= 0) return false;
        double omega = 2 * Math.PI / period;
        double displacement = Value - Target;
        double velocity = Velocity;
        if (damping >= 0.999)
        {
            double c = velocity + omega * displacement;
            double decay = Math.Exp(-omega * seconds);
            Value = Target + (displacement + c * seconds) * decay;
            Velocity = (velocity - omega * c * seconds) * decay;
        }
        else
        {
            double decayRate = damping * omega;
            double frequency = omega * Math.Sqrt(1 - damping * damping);
            double c = (velocity + decayRate * displacement) / frequency;
            double sin = Math.Sin(frequency * seconds);
            double cos = Math.Cos(frequency * seconds);
            double wave = displacement * cos + c * sin;
            double decay = Math.Exp(-decayRate * seconds);
            Value = Target + decay * wave;
            Velocity = decay * (-decayRate * wave + frequency * (-displacement * sin + c * cos));
        }
        if (Math.Abs(Value - Target) < 0.0001 && Math.Abs(Velocity) < 0.001)
        {
            Snap();
            return true;
        }
        return false;
    }
}
