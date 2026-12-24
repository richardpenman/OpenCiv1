using Avalonia.Controls;

// The desktop dialogs, answered without a window: a question gets "yes" (or OK), a text box its default text.
namespace OpenCiv1.UI
{
	public static class MessageBox
	{
		public static MessageBoxResult Show(params object?[] args)
		{
			MessageBoxButtons buttons = args.OfType<MessageBoxButtons>().FirstOrDefault();

			return buttons switch
			{
				MessageBoxButtons.OKCancel => MessageBoxResult.OK,
				MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel => MessageBoxResult.Yes,
				_ => MessageBoxResult.OK
			};
		}
	}

	public static class EditBox
	{
		public static string? ShowEditBoxDialog(Window owner, string title, string? placeholderText, string? defaultValue, int maxTextLength, bool allowEmptyText)
		{
			return defaultValue;
		}
	}
}
