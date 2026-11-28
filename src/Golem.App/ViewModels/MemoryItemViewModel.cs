using CommunityToolkit.Mvvm.ComponentModel;
using Golem.Core.Models;

namespace Golem.App.ViewModels;

/// <summary>Un recuerdo editable en la pestaña Memoria de Ajustes.</summary>
public partial class MemoryItemViewModel : ViewModelBase
{
    private readonly MemoryItem _model;

    public MemoryItemViewModel(MemoryItem model)
    {
        _model = model;
        _text = model.Text;
    }

    [ObservableProperty]
    private string _text;

    public string DateLabel => _model.CreatedAt.ToString("d");

    public MemoryItem ToModel() => new()
    {
        Id = _model.Id,
        Text = Text.Trim(),
        CreatedAt = _model.CreatedAt
    };
}
