using CommunityToolkit.Mvvm.ComponentModel;

namespace Fussballturnierverwaltung.Praesentation.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    public virtual Task AktivierenAsync() => Task.CompletedTask;
}
