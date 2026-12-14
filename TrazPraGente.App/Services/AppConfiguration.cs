namespace TrazPraGente.App.Services;

public static class AppConfiguration
{
    private const string ApiBaseUrlPreferenceKey = "TrazPraGente.ApiBaseUrl";
    private const string DefaultApiBaseUrl = "https://api-trazpragente-prd-h5bgfga2d5hcaff8.westus2-01.azurewebsites.net";

    public static string ApiBaseUrl
    {
        get
        {
            var saved = Preferences.Default.Get(ApiBaseUrlPreferenceKey, string.Empty);
            if (!string.IsNullOrWhiteSpace(saved))
            {
                return saved.TrimEnd('/');
            }

            return DefaultApiBaseUrl;
        }
        set => Preferences.Default.Set(ApiBaseUrlPreferenceKey, value.TrimEnd('/'));
    }
}
