using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Neodash_Mod_Loader.Models;
using Neodash_Mod_Loader.Services;

namespace Neodash_Mod_Loader;

public sealed class UiModPrompts(IDesktopDialogs dialogs, IProfileService profiles, IModWorkspace workspace) : IModPrompts
{
    public async Task<string?> ProfileNameAsync(ModProfile? renaming = null)
    {
        var name = new TextBox
        {
            Text = renaming?.Name ?? "",
            Header = "Profile name",
            MaxLength = profiles.MaxNameLength
        };
        var content = new StackPanel { Spacing = 12 };
        if (renaming is null)
            content.Children.Add(Explanation("The new profile starts with the mods enabled right now."));
        content.Children.Add(name);

        bool accepted = await ShowNamePromptAsync(renaming is null ? "New profile" : "Rename profile",
            renaming is null ? "Create" : "Rename", content, name, text => profiles.ValidateName(text, renaming));
        return accepted ? name.Text.Trim() : null;
    }

    public async Task<(string Name, bool OpenFolder)?> NewLuaModAsync()
    {
        var name = new TextBox
        {
            Header = "Mod name",
            PlaceholderText = "MyLuaMod",
            MaxLength = workspace.MaxLuaModNameLength
        };
        var location = Explanation("");
        location.IsTextSelectionEnabled = true;
        var openFolder = new CheckBox { Content = "Open mod folder after creating", IsChecked = true };
        var content = new StackPanel { Spacing = 12 };
        content.Children.Add(Explanation("Create an enabled UE4SS Lua mod with a starter main.lua. Edit the script to add your mod’s behavior."));
        content.Children.Add(name);
        content.Children.Add(location);
        content.Children.Add(openFolder);

        string? Validate(string text)
        {
            string? error;
            try
            {
                error = workspace.ValidateLuaModName(text);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                error = "Couldn't check the mod folders. Check access to the game folder, then try again.";
            }
            location.Text = @"Mods\" + (error is null ? text : "<mod name>") + @"\Scripts\main.lua";
            return error;
        }

        bool accepted = await ShowNamePromptAsync("Create Lua mod", "Create mod", content, name, Validate);
        return accepted ? (name.Text, openFolder.IsChecked == true) : null;
    }

    public async Task<ModFolderLocation?> ChooseModFolderAsync(string modName, IReadOnlyList<ModFolderLocation> folders)
    {
        var picker = new ComboBox
        {
            Header = "Mod folder",
            ItemsSource = folders.Select(folder => folder.Name).ToList(),
            SelectedIndex = 0,
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        var dialog = CreateDialog("Open " + modName + " folder", "Open folder", picker);
        dialog.Opened += (_, _) => picker.Focus(FocusState.Programmatic);
        return await dialogs.ShowDialogAsync(dialog) == ContentDialogResult.Primary && picker.SelectedIndex >= 0
            ? folders[picker.SelectedIndex] : null;
    }

    private async Task<bool> ShowNamePromptAsync(string title, string primary, StackPanel content, TextBox name,
        Func<string, string?> validate)
    {
        var dialog = CreateDialog(title, primary, content);
        void Validate()
        {
            string? error = validate(name.Text);
            dialog.IsPrimaryButtonEnabled = error is null;
            name.Description = string.IsNullOrWhiteSpace(name.Text) ? null : error;
        }

        name.TextChanged += (_, _) => Validate();
        dialog.Opened += (_, _) =>
        {
            name.Focus(FocusState.Programmatic);
            name.SelectAll();
        };
        Validate();
        return await dialogs.ShowDialogAsync(dialog) == ContentDialogResult.Primary;
    }

    private static ContentDialog CreateDialog(string title, string primary, FrameworkElement content) => new()
    {
        Title = title,
        Content = content,
        PrimaryButtonText = primary,
        CloseButtonText = "Cancel",
        DefaultButton = ContentDialogButton.Primary
    };

    private static TextBlock Explanation(string text) => new() { Text = text, TextWrapping = TextWrapping.Wrap };
}
