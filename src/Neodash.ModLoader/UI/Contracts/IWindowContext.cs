using Microsoft.UI;
using Microsoft.UI.Xaml;

namespace Neodash_Mod_Loader.Services;
public interface IWindowContext : IWindowTheme
{
    WindowId WindowId { get; }

    XamlRoot XamlRoot { get; }

    void Attach(Window window, FrameworkElement root);
    void Post(Action action);
}
