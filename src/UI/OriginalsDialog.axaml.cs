using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace OpenCiv1.UI;

/// <summary>
/// Asks for the player's copy of the original game: offers the one found on this computer, or a folder or zip the player
/// chooses. Closes with true when its files have been copied (see OriginalFiles).
/// </summary>
public partial class OriginalsDialog : Window
{
	private string? found;

	public OriginalsDialog()
	{
		InitializeComponent();

		this.Opened += this.OriginalsDialog_Opened;
	}

	private async void OriginalsDialog_Opened(object? sender, EventArgs e)
	{
		this.found = await Task.Run(OriginalFiles.Search);

		// (the player may have chosen a wrong one meanwhile: that message stays)
		if (this.found != null)
		{
			this.message.Text = $"Found: {this.found}";
			this.useFound.IsVisible = true;
		}
		else if (!this.chosen)
		{
			this.message.Text = "The game was not found on this computer. Choose the folder it is in, or a zip of it.";
		}
	}

	private bool chosen = false;

	private async void UseFound_Click(object? sender, RoutedEventArgs e)
	{
		if (this.found != null)
			await Use(this.found);
	}

	private async void ChooseFolder_Click(object? sender, RoutedEventArgs e)
	{
		IReadOnlyList<IStorageFolder> folders = await this.StorageProvider.OpenFolderPickerAsync(
			new FolderPickerOpenOptions { Title = "The folder of the original game" });

		await Use(folders.FirstOrDefault()?.TryGetLocalPath());
	}

	private async void ChooseZip_Click(object? sender, RoutedEventArgs e)
	{
		IReadOnlyList<IStorageFile> files = await this.StorageProvider.OpenFilePickerAsync(
			new FilePickerOpenOptions { Title = "A zip of the original game", FileTypeFilter = [new FilePickerFileType("Zip files") { Patterns = ["*.zip", "*.ZIP"] }] });

		await Use(files.FirstOrDefault()?.TryGetLocalPath());
	}

	private void Cancel_Click(object? sender, RoutedEventArgs e) => Close(false);

	private async Task Use(string? source)
	{
		if (source == null)
			return;

		this.chosen = true;
		this.IsEnabled = false;
		this.message.Text = "Copying the files...";

		try
		{
			await Task.Run(() => OriginalFiles.Import(source));
			Close(true);
		}
		catch (InvalidDataException)
		{
			this.message.Text = $"The original game's pictures (TER257.PIC and others) are not in {source}. Nothing was changed.";
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			this.message.Text = $"The files could not be copied: {ex.Message}";
		}

		this.IsEnabled = true;
	}
}
