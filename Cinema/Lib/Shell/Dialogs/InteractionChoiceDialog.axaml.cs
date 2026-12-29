using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using StillDeep.Intelligence.Contracts.V1;
using StillDeep.Shared.Access;
using RpcException = Grpc.Core.RpcException;

namespace StillDeep.Examples.Cinema.Shell.Dialogs;

/// <summary>
/// A question with its choices: an extension's, returned by the contract (<c>CartResponse.question</c>,
/// <c>Cart.pending_interactions</c>), or one the screen asks (the amount of a card): choose among the proposals, search
/// further (<c>DocumentService.ListDocuments</c>), or skip when the question allows it.
/// </summary>
[SignedInPage]
public partial class InteractionChoiceDialog : PosDialog
{
    /// <summary>Records offered by a search.</summary>
    private const int SearchLimit = 50;

    private readonly Interaction _question;
    private int _searched;

    /// <summary>Answer: the chosen id (empty for « Passer ») and its label.</summary>
    public sealed record ChoiceAnswer(string Value, string? Label);

    /// <summary>Every call this dialog makes to the POS core (InteractionChoiceDialog.Core.cs).</summary>
    private readonly InteractionChoiceCore _core;

    private InteractionChoiceDialog(PosContext context, Interaction question) : base(context)
    {
        _core = new InteractionChoiceCore(context.Screen);
        _question = question;
        InitializeComponent();
        Title = question.Title;
        QuestionTitle.Text = question.Title;
        QuestionMessage.Text = question.Message;
        QuestionMessage.IsVisible = !string.IsNullOrWhiteSpace(question.Message);
        SearchPanel.IsVisible = question.SearchDocumentType.Length > 0;
        SearchLabel.Text = L("Chercher parmi toutes les fiches", "Search all records");
        SkipButton.Content = L("Passer", "Skip");
        SkipButton.IsVisible = !question.Required;
        CancelButton.Content = L("Annuler", "Cancel");
        ChooseButton.Content = L("Choisir", "Choose");
        ShowChoices(question.Choices);
        // Nothing to choose yet: search first.
        if (SearchPanel.IsVisible && question.Choices.Count == 0) FirstField = Search;
    }

    /// <summary>Answer to give back to the post with the gesture; null if the dialog is closed without answering.</summary>
    public static async Task<string?> ShowAsync(PosContext context, Interaction question)
        => (await AskAsync(context, question))?.Value;

    /// <summary>Answer and label chosen; null if the dialog is closed without answering.</summary>
    public static Task<ChoiceAnswer?> AskAsync(PosContext context, Interaction question)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(question);
        return context.ShowDialogAsync<ChoiceAnswer>(new InteractionChoiceDialog(context, question));
    }

    private void ShowChoices(IEnumerable<InteractionChoice> choices)
    {
        List<InteractionChoice> list = [.. choices];
        Choices.ItemsSource = list;
        Choices.SelectedIndex = list.Count > 0 ? 0 : -1;
    }

    /// <summary>Records of the type the question accepts; a more recent keystroke replaces the late answer.</summary>
    private async void OnSearchChanged(object? sender, TextChangedEventArgs e)
    {
        int searched = ++_searched;
        string text = (Search.Text ?? string.Empty).Trim();
        if (text.Length < 2)
        {
            ShowChoices(_question.Choices);
            return;
        }
        ErrorText.IsVisible = false;
        ListDocumentsResponse found;
        try
        {
            found = await _core.SearchDocumentsAsync(_question.SearchDocumentType, text, SearchLimit);
        }
        catch (RpcException ex)
        {
            ErrorText.Text = Screen.Explain(ex);
            ErrorText.IsVisible = true;
            return;
        }
        if (searched != _searched) return;
        ShowChoices(found.Documents.Select(d => new InteractionChoice { Value = d.DocumentId, Label = d.Label }));
    }

    private void OnChoose(object? sender, RoutedEventArgs e)
    {
        if (Choices.SelectedItem is InteractionChoice choice) Close(new ChoiceAnswer(choice.Value, choice.Label));
    }

    private void OnDoubleTapped(object? sender, TappedEventArgs e) => OnChoose(sender, e);

    private void OnSkip(object? sender, RoutedEventArgs e) => Close(new ChoiceAnswer(string.Empty, null));

    private void OnCancel(object? sender, RoutedEventArgs e) => Close();
}
