using Avalonia.Controls;
using OpenCiv1.Browser;

// Browser versions of the desktop dialogs the game code opens (src/UI is not part of the browser build).
// They are shown by the page: the game thread waits while the host shows them (BrowserHost.RunOnPage).
namespace OpenCiv1.UI
{
	public static class MessageBox
	{
		/// <summary>Accepts every desktop overload: an optional owner window, the text, the title, then icon and buttons.</summary>
		public static MessageBoxResult Show(params object?[] args)
		{
			List<object?> rest = args.Where(a => a is not Window).ToList();
			string text = rest.Count > 0 ? rest[0]?.ToString() ?? "" : "";
			string title = rest.Count > 1 && rest[1] is string t ? t : "OpenCiv1";
			MessageBoxButtons buttons = rest.OfType<MessageBoxButtons>().FirstOrDefault();
			bool question = buttons is MessageBoxButtons.OKCancel or MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel;

			if (question)
			{
				bool yes = BrowserHost.RunOnPage(() => BrowserHost.Confirm($"{title}\n\n{text}"));

				return buttons == MessageBoxButtons.OKCancel ?
					(yes ? MessageBoxResult.OK : MessageBoxResult.Cancel) :
					(yes ? MessageBoxResult.Yes : MessageBoxResult.No);
			}

			BrowserHost.RunOnPage(() => { BrowserHost.Alert($"{title}\n\n{text}"); return true; });

			return MessageBoxResult.OK;
		}
	}

	public static class EditBox
	{
		public static string? ShowEditBoxDialog(Window owner, string title, string? placeholderText, string? defaultValue, int maxTextLength, bool allowEmptyText)
		{
			string? value = BrowserHost.RunOnPage(() => BrowserHost.Prompt(placeholderText ?? title, defaultValue ?? ""));

			if (value == null)
				return defaultValue;

			value = value.Trim();

			if (value.Length > maxTextLength)
				value = value[..maxTextLength];

			return (value.Length == 0 && !allowEmptyText) ? defaultValue : value;
		}
	}
}
