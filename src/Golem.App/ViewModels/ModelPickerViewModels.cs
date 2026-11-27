using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Golem.Core.Models;

namespace Golem.App.ViewModels;

/// <summary>Un motor dentro del selector de modelos, con sus modelos instalados.</summary>
public partial class ModelGroupViewModel : ViewModelBase
{
    public ModelGroupViewModel(ConnectionProfile connection)
    {
        Connection = connection;
    }

    public ConnectionProfile Connection { get; }
    public string Name => Connection.Name;

    public ObservableCollection<ModelChoiceViewModel> Models { get; } = new();

    [ObservableProperty]
    private bool _isLoading = true;

    [ObservableProperty]
    private bool _isOnline;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    public bool HasMessage => !string.IsNullOrEmpty(Message);
}

/// <summary>Un modelo que se puede elegir en el selector.</summary>
public sealed class ModelChoiceViewModel
{
    public ModelChoiceViewModel(ConnectionProfile connection, string model, bool isActive, Action<ModelChoiceViewModel> choose)
    {
        Connection = connection;
        Model = model;
        IsActive = isActive;
        ChooseCommand = new RelayCommand(() => choose(this));
    }

    public ConnectionProfile Connection { get; }
    public string Model { get; }
    public bool IsActive { get; }
    public IRelayCommand ChooseCommand { get; }
}
