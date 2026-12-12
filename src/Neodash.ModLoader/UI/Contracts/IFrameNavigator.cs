using Microsoft.UI.Xaml.Controls;

namespace Neodash_Mod_Loader.Services;

public interface IFrameNavigator : IFrameRoute
{
    bool IsContentReady { get; }

    void AttachRoot(Frame frame);
}
