using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.App.Localization;
using Golem.Core.Models;

namespace Golem.App.ViewModels;

/// <summary>Copia editable de un perfil, usada en la pestaña "Perfiles" de Ajustes.</summary>
public partial class ProfileEditorViewModel : ViewModelBase
{
    public ProfileEditorViewModel(Profile profile)
    {
        Id = profile.Id;
        _icon = profile.Icon;
        _name = profile.Name;
        _instructions = profile.Instructions;
        _preferredModel = profile.PreferredModel ?? string.Empty;
    }

    public string Id { get; }

    [ObservableProperty]
    private string _icon;

    [ObservableProperty]
    private string _name;

    [ObservableProperty]
    private string _instructions;

    [ObservableProperty]
    private string _preferredModel;

    public Profile ToModel() => new()
    {
        Id = Id,
        Icon = string.IsNullOrWhiteSpace(Icon) ? "🪨" : Icon.Trim(),
        Name = string.IsNullOrWhiteSpace(Name) ? Loc.T("NewProfileName") : Name.Trim(),
        Instructions = Instructions.Trim(),
        PreferredModel = string.IsNullOrWhiteSpace(PreferredModel) ? null : PreferredModel.Trim()
    };
}

/// <summary>Un perfil en el menú de "Nueva conversación".</summary>
public sealed class ProfileOptionViewModel
{
    public ProfileOptionViewModel(Profile profile, bool isActive, Action<Profile> choose)
    {
        Profile = profile;
        IsActive = isActive;
        ChooseCommand = new RelayCommand(() => choose(profile));
    }

    public Profile Profile { get; }
    public string Icon => Profile.Icon;
    public string Name => Profile.Name;
    public bool IsActive { get; }
    public IRelayCommand ChooseCommand { get; }
}

/// <summary>Perfiles que se crean la primera vez, en el idioma de la interfaz.</summary>
public static class ProfileDefaults
{
    public static List<Profile> Create(string golemInstructions) =>
    [
        new() { Icon = "🪨", Name = "Golem", Instructions = string.IsNullOrWhiteSpace(golemInstructions) ? Loc.T("ProfileGolemPrompt") : golemInstructions },
        new() { Icon = "💻", Name = Loc.T("ProfileCoderName"), Instructions = Loc.T("ProfileCoderPrompt") },
        new() { Icon = "🌍", Name = Loc.T("ProfileTranslatorName"), Instructions = Loc.T("ProfileTranslatorPrompt") },
        new() { Icon = "🎓", Name = Loc.T("ProfileTeacherName"), Instructions = Loc.T("ProfileTeacherPrompt") },
        new() { Icon = "✍️", Name = Loc.T("ProfileWriterName"), Instructions = Loc.T("ProfileWriterPrompt") }
    ];
}
