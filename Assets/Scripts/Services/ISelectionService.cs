using SpaceRTS.Models.Interfaces;

namespace SpaceRTS.Services
{
	/// <summary>
	/// Minimal abstraction for selecting an item in the world.
	/// </summary>
	public interface ISelectionService
	{
		/// <summary>
		/// Gets the current selection for observers initializing between selection events.
		/// </summary>
		ISelectable CurrentSelection { get; }

		/// <summary>
		/// Selects the specified item, updates the camera target, and publishes a selection changed event.
		/// </summary>
		/// <param name="selection">The item to select, or null to clear the selection.</param>
		void Select(ISelectable selection);
	}
}
