using System;
using NUnit.Framework;
using SpaceRTS.Managers.Enums;
using SpaceRTS.Simulation;
using SpaceRTS.UI;

namespace SpaceRTS.Tests.UI
{
	/// <summary>
	/// Verifies duration rounding, simulation dates, and unavailable estimate formatting.
	/// </summary>
	public class ShipTravelDisplayTextTests
	{
		/// <summary>
		/// Formats conservative whole-minute durations without real-time speed conversion.
		/// </summary>
		/// <param name="minutes">Estimated simulation minutes.</param>
		/// <param name="expected">The expected duration label.</param>
		[TestCase(0d, "0d 00h 00m")]
		[TestCase(0.1d, "0d 00h 01m")]
		[TestCase(1501d, "1d 01h 01m")]
		public void Duration_RoundsUp(double minutes, string expected) =>
			Assert.AreEqual(expected, ShipTravelDisplayText.FormatDuration(minutes));

		/// <summary>
		/// Rejects invalid or unrepresentable durations without throwing.
		/// </summary>
		[Test]
		public void InvalidEstimates_AreUnavailable()
		{
			double?[] invalid = { null, -1d, double.NaN, double.PositiveInfinity, double.MaxValue };
			foreach (double? value in invalid)
				Assert.AreEqual("Unavailable", ShipTravelDisplayText.FormatDuration(value));
			Assert.AreEqual("Unavailable", ShipTravelDisplayText.FormatArrival(1d, null));
		}

		/// <summary>
		/// Computes simulation arrival dates independently of pause and clock speed.
		/// </summary>
		[Test]
		public void Arrival_UsesCurrentSimulationCalendarAndCeilingMinutes()
		{
			SimulationClock clock = new(new DateTime(2050, 1, 1, 0, 0, 0, DateTimeKind.Utc), 60, 1, 60d, 1000);
			Assert.AreEqual("2050-01-01 01:02", ShipTravelDisplayText.FormatArrival(1.1d, clock));
			clock.ApplySpeedRequest(GameSpeed.x10);
			Assert.AreEqual("2050-01-01 01:02", ShipTravelDisplayText.FormatArrival(1.1d, clock));
		}

		/// <summary>
		/// Handles calendar overflow and dates beyond the Gregorian representation safely.
		/// </summary>
		[Test]
		public void Arrival_OutsideCalendarRangeIsUnavailable()
		{
			SimulationClock clock = new(DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc), 0, 1, 60d, 1000);
			Assert.AreEqual("Unavailable", ShipTravelDisplayText.FormatArrival(1d, clock));
			Assert.AreEqual("Unavailable", ShipTravelDisplayText.FormatArrival(1e18, clock));
		}
	}
}
