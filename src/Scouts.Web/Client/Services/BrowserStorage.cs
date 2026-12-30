using Microsoft.JSInterop;

namespace Scouts.Web.Client.Services;

public sealed class BrowserStorage(IJSRuntime js)
{
    public ValueTask<string?> GetAsync(string key) => js.InvokeAsync<string?>("scouts.get", key);
    public ValueTask SetAsync(string key, string value) => js.InvokeVoidAsync("scouts.set", key, value);
    public ValueTask RemoveAsync(string key) => js.InvokeVoidAsync("scouts.remove", key);
    public ValueTask ApplyDocumentAsync(string language, bool dark) => js.InvokeVoidAsync("scouts.applyDocument", language, dark);
}
