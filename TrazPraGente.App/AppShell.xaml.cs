using TrazPraGente.App.Views;

namespace TrazPraGente.App;

public partial class AppShell : Shell
{
    public AppShell()
    {
        InitializeComponent();

        Routing.RegisterRoute(nameof(NovoPedidoPage), typeof(NovoPedidoPage));
        Routing.RegisterRoute(nameof(MercadoPage), typeof(MercadoPage));
        Routing.RegisterRoute(nameof(AmigosPage), typeof(AmigosPage));
    }
}
