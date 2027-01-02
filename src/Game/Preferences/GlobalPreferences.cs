using OpenCiv1.UI;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Xml.Serialization;

namespace OpenCiv1
{
	/// <summary>
	/// Reads and writes the preferences with code made at build time: the browser version has no reflection for JSON
	/// </summary>
	[JsonSerializable(typeof(GlobalPreferences))]
	internal partial class GlobalPreferencesJson : JsonSerializerContext
	{
	}

	/// <summary>
	/// This class encapsulates Global settings for the game
	/// </summary>
	public class GlobalPreferences
	{
		private GlobalDebugPreferences _debugSettings = new GlobalDebugPreferences();
		private bool _saveGameWarning = false;
		public GlobalPreferences() { }

		/// <summary>
		/// Settings used for Debugging the game
		/// </summary>
		public GlobalDebugPreferences Debug { get => this._debugSettings; set => this._debugSettings = value; }

		/// <summary>
		/// The wide map view: a 16:9 screen (352 x 200) whose map shows 17 squares across instead of the original's 15
		/// (the other screens keep the original's 320 x 200, with bars at the sides). Read when the game starts.
		/// </summary>
		public bool WideMap { get; set; } = false;

		/// <summary>
		/// Fog of war: the painted map shows the explored land that none of the player's units and cities sees now darker (an
		/// addition: the original shows all explored land alike, as the map with the original graphics always does)
		/// </summary>
		public bool FogOfWar { get; set; } = false;

		/// <summary>
		/// Classic graphics: the original game's pictures, when its files are there; otherwise the new ones in any case
		/// </summary>
		public bool ClassicGraphics { get; set; } = true;

		[XmlIgnore]
		[JsonIgnore]
		public bool SaveGameWarning { get => this._saveGameWarning; set => this._saveGameWarning = value; }


		private static string GetFullSettingsPath(string path)
		{
			return $"{path}{Path.DirectorySeparatorChar}Preferences.json";
		}

		public static GlobalPreferences DeSerializeFromJSON(OpenCiv1Game game, string path)
		{
			string fullPath = GetFullSettingsPath(path);
			GlobalPreferences newPreferences = new GlobalPreferences();

			try
			{
				if (File.Exists(fullPath))
				{
					GlobalPreferences? preferences = JsonSerializer.Deserialize(File.ReadAllText(fullPath), GlobalPreferencesJson.Default.GlobalPreferences);

					if (preferences != null)
					{
						return preferences;
					}

					MessageBox.Show(game.MainWindow, $"Can not read '{Path.GetFileName(fullPath)}', the file exists, but could not be read", "Error", 
						MessageBoxIcon.Error, MessageBoxButtons.OK);

					newPreferences.SaveGameWarning = true;
				}
			}
			catch(Exception e)
			{
				MessageBox.Show(game.MainWindow, $"Can not read '{Path.GetFileName(fullPath)}'.\nException message: '{e.Message}'", "Error",
					MessageBoxIcon.Error, MessageBoxButtons.OK);
			}

			return newPreferences;
		}

		public void SerializeToJSON(OpenCiv1Game game, string path)
		{
			string fullPath = GetFullSettingsPath(path);

			if (!this._saveGameWarning || MessageBox.Show(game.MainWindow, $"There was an error reading '{Path.GetFileName(fullPath)}'. Are you sure you want to try to overwrite it?", 
				"Overwrite preferences", MessageBoxIcon.Question, MessageBoxButtons.YesNo) == MessageBoxResult.Yes)
			{
				try
				{
					File.WriteAllText(fullPath, JsonSerializer.Serialize(this, GlobalPreferencesJson.Default.GlobalPreferences));
				}
				catch (Exception e)
				{
					MessageBox.Show(game.MainWindow, $"Can not write '{Path.GetFileName(fullPath)}'.\nException message: '{e.Message}'", "Error",
						MessageBoxIcon.Error, MessageBoxButtons.OK);
				}
			}
		}
	}
}
