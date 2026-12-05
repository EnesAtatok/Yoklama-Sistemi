using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;

namespace Yoklama.Arayuz
{
    /// <summary>
    /// Üç masaüstü programının ortak uygulama sınıfı: açık tema, mavi vurgu rengi ve ortak stiller.
    /// Her program bundan türer ve <see cref="IlkPencereyiAc"/>'ta kendi ilk penceresini açar.
    /// </summary>
    public abstract class TemaliUygulama : Application
    {
        public override void Initialize()
        {
            RequestedThemeVariant = ThemeVariant.Light;
            var fluent = new FluentTheme();
            // Vurgu rengi işletim sistemindeki ayardan değil, temadan gelsin (anahtarlar, seçimler hep mavi)
            fluent.Palettes[ThemeVariant.Light] = new ColorPaletteResources { Accent = Tema.BirincilRenk };
            Styles.Add(fluent);
            Styles.Add(new TemaStilleri());
        }

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime masaustu)
                IlkPencereyiAc(masaustu);
            base.OnFrameworkInitializationCompleted();
        }

        /// <summary>İlk pencereyi açar (ör. masaustu.MainWindow = new AnaPencere()).</summary>
        protected abstract void IlkPencereyiAc(IClassicDesktopStyleApplicationLifetime masaustu);

        /// <summary>
        /// Programın Main'inden çağrılır. Yazı tipi her iki işletim sisteminde de aynı olsun diye Inter
        /// (paketle gelir, Türkçe harfleri destekler) varsayılan yapılır.
        /// </summary>
        public static int Calistir<TUygulama>(string[] args) where TUygulama : TemaliUygulama, new()
        {
            return AppBuilder.Configure<TUygulama>()
                .UsePlatformDetect()
                .WithInterFont()
                .With(new FontManagerOptions { DefaultFamilyName = "fonts:Inter#Inter" })
                .LogToTrace()
                .StartWithClassicDesktopLifetime(args ?? Array.Empty<string>());
        }
    }
}
