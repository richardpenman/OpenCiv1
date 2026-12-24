using Avalonia.Controls;

// The desktop dialogs, answered without a window: every question gets the answer the script set
// (Runner.NextAnswer, default "yes" / the default text), and each one is written to the log.
namespace OpenCiv1.UI
{
	public static class MessageBox
	{
		public static MessageBoxResult Show(params object?[] args)
		{
			List<object?> rest = args.Where(a => a is not Window).ToList();
			string text = rest.Count > 0 ? rest[0]?.ToString() ?? "" : "";
			MessageBoxButtons buttons = rest.OfType<MessageBoxButtons>().FirstOrDefault();
			string answer = Runner.TakeAnswer() ?? "yes";
			bool yes = !answer.Equals("no", StringComparison.OrdinalIgnoreCase);

			// an error box is logged as one, so the suite fails the test, as it does on a popup in the browser
			string kind = rest.OfType<MessageBoxIcon>().Any(i => i == MessageBoxIcon.Error) ? "error box" : "message box";
			Runner.Log($"{kind}: {text.Replace('\n', ' ')} -> {(buttons == MessageBoxButtons.OK ? "OK" : answer)}");

			return buttons switch
			{
				MessageBoxButtons.OKCancel => yes ? MessageBoxResult.OK : MessageBoxResult.Cancel,
				MessageBoxButtons.YesNo or MessageBoxButtons.YesNoCancel => yes ? MessageBoxResult.Yes : MessageBoxResult.No,
				_ => MessageBoxResult.OK
			};
		}
	}

	public static class EditBox
	{
		public static string? ShowEditBoxDialog(Window owner, string title, string? placeholderText, string? defaultValue, int maxTextLength, bool allowEmptyText)
		{
			string? answer = Runner.TakeAnswer() ?? defaultValue;

			Runner.Log($"text box: {placeholderText ?? title} -> {answer}");

			return answer;
		}
	}
}
