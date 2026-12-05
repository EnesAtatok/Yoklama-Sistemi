using Avalonia.Markup.Xaml;
using Avalonia.Styling;

namespace Yoklama.Arayuz
{
    /// <summary>TemaStilleri.axaml'daki ortak stiller.</summary>
    public class TemaStilleri : Styles
    {
        public TemaStilleri()
        {
            AvaloniaXamlLoader.Load(this);
        }
    }
}
