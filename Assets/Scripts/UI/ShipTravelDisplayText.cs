using System;
using System.Globalization;
using SpaceRTS.Simulation;

namespace SpaceRTS.UI
{
	/// <summary>
	/// Formats estimates to the current target position without predicting interception or insertion delays.
	/// </summary>
	public static class ShipTravelDisplayText
	{
		/// <summary>
		/// Formats a simulation duration rounded up to whole minutes.
		/// </summary>
		/// <param name="minutes">Estimated simulation minutes, or null when unavailable.</param>
		/// <returns>A duration label, or Unavailable for invalid or unrepresentable estimates.</returns>
		public static string FormatDuration(double? minutes)
		{
			// Invalid or excessively large estimates have no useful duration representation.
			if (!TryRoundMinutes(minutes, out long rounded))
				return "Unavailable";
			return string.Format(CultureInfo.InvariantCulture, "{0}d {1:00}h {2:00}m", rounded / 1440, rounded / 60 % 24, rounded % 60);
		}

		/// <summary>
		/// Formats an estimated simulation timestamp using the current calendar and rounded-up duration.
		/// </summary>
		/// <param name="minutes">Estimated remaining simulation minutes.</param>
		/// <param name="clock">The simulation clock supplying the current date and epoch.</param>
		/// <returns>The estimated arrival timestamp, or Unavailable outside the supported calendar range.</returns>
		public static string FormatArrival(double? minutes, ISimulationClock clock)
		{
			// The clock may not yet be registered during startup.
			if (clock == null || !TryRoundMinutes(minutes, out long rounded))
				return "Unavailable";
			try
			{
				return clock.Calendar.AddMinutes(rounded).Format(clock.EpochUtc);
			}
			catch (ArgumentOutOfRangeException)
			{
				return "Unavailable";
			}
			catch (OverflowException)
			{
				return "Unavailable";
			}
		}

		/// <summary>
		/// Validates an estimate and rounds it conservatively to whole simulation minutes.
		/// </summary>
		/// <param name="minutes">The nullable duration estimate.</param>
		/// <param name="rounded">The whole-minute duration when valid.</param>
		/// <returns>True when the duration is finite, nonnegative, and safely representable.</returns>
		private static bool TryRoundMinutes(double? minutes, out long rounded)
		{
			rounded = 0;
			// Reject the rounded long boundary as doubles cannot distinguish it from long.MaxValue + 1.
			if (!minutes.HasValue || double.IsNaN(minutes.Value) || double.IsInfinity(minutes.Value) ||
				minutes.Value < 0d || Math.Ceiling(minutes.Value) >= (double)long.MaxValue)
				return false;
			rounded = (long)Math.Ceiling(minutes.Value);
			return true;
		}
	}
}
