using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;

namespace c5m._2d6Dungeon.Mobile;

public partial class MainPage : ContentPage
{
    private readonly SqliteD6Service d6Service;
    private readonly ILogger<MainPage> logger;

    // The XAML is the only code that names HeadOutlet, and that does not stop the trimmer of a Release build
    // from removing its constructor: the page then shows the Blazor error bar ("CtorNotLocated").
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(HeadOutlet))]
    public MainPage(SqliteD6Service d6Service, ILogger<MainPage> logger)
    {
        InitializeComponent();
        this.d6Service = d6Service;
        this.logger = logger;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();

        var problem = await OfflineServices.PrepareSavesAsync(d6Service, logger);
        if (problem is not null)
        {
            await DisplayAlertAsync("Saved games", problem, "OK");
        }
    }
}
