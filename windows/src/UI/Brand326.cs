using System;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;

namespace Miu {
    internal static class Brand326 {
        static bool registered;

        // Call once on the application dispatcher, before constructing any windows.
        public static void Register() {
            Application.Current.Dispatcher.VerifyAccess();
            if (registered) return;
            using var input = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "assets", "icons", "miu.ico"));
            var decoder = new IconBitmapDecoder(input, BitmapCreateOptions.PreservePixelFormat,
                BitmapCacheOption.OnLoad);
            var icon = decoder.Frames[decoder.Frames.Count - 1];
            icon.Freeze();
            // The first native layout also reaches windows with no Loaded subscribers.
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.SizeChangedEvent,
                new SizeChangedEventHandler((sender, args) => {
                    if (sender is Window window && !ReferenceEquals(window.Icon, icon))
                        window.SetCurrentValue(Window.IconProperty, icon);
                }), true);
            registered = true;
        }
    }
}
