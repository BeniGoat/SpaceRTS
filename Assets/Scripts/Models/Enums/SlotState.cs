namespace SpaceRTS.Models.Enums
{
	/// <summary>
	/// Represents the current allocation state of a slot.
	/// </summary>
	/// <remarks>Indicates whether a slot is available, temporarily held, or currently in use.</remarks>
	public enum SlotState
	{
		Free,
		Reserved,
		Occupied,
	}
}
