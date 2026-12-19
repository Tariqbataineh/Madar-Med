Asyntai AI Chatbot - nopCommerce plugin
=======================================

Version 1.10, for nopCommerce 5.00 (net10.0) and 4.90 (net9.0).
Author: Advanced AI s.r.o. - hello@asyntai.com

HOW TO BUILD

1. Get the nopCommerce source of your version and open the solution.
2. Copy this folder into src/Plugins/.
3. For nopCommerce 4.90 only: set TargetFramework to net9.0 in the .csproj
   and SupportedVersions to [ "4.90" ] in plugin.json.
4. Build it:
   dotnet build src/Plugins/Nop.Plugin.Widgets.Asyntai/Nop.Plugin.Widgets.Asyntai.csproj -c Release -p:SolutionDir=<path>/src/
   The output lands in src/Presentation/Nop.Web/Plugins/Widgets.Asyntai.
5. Start the store, open Configuration > Local plugins, install the plugin,
   then press "Restart application to apply changes".
6. Press Configure, then Get started.

WHAT IT DOES

The plugin implements IWidgetPlugin and renders one script into the
BodyEndHtmlTagBefore zone. That script loads the Asyntai chat widget.

Get started connects the store to an Asyntai account. When "Let the chatbot
read your products and pages" is ticked, the store serves a signed, read-only
feed at /asyntai-feed/products and /asyntai-feed/pages (Asyntai store feed v1).
It holds published products, categories and topic pages as a guest sees them.
Every feed request must be signed with a secret that only this store and
Asyntai know; everything else gets 403. The secret is never printed into a page.

There are no third-party dependencies and no NuGet packages. The only
project reference is Nop.Web, as in the official widget plugins.

FILES

AsyntaiPlugin.cs                          install, update, uninstall, texts, widget zone
AsyntaiSettings.cs                        settings and the connection
AsyntaiDefaults.cs                        constants
Components/WidgetsAsyntaiViewComponent.cs builds the storefront script
Controllers/WidgetsAsyntaiController.cs   the admin Configure page and connect actions
Controllers/AsyntaiFeedController.cs      the signed product and page feed
Services/AsyntaiFeedService.cs            signature check, products, categories, topics
Services/AsyntaiRemote.cs                 server-side calls to Asyntai
Infrastructure/RouteProvider.cs           the admin and feed routes
Infrastructure/NopStartup.cs              service registration
Models/ConfigurationModel.cs              the Configure view model
Views/                                    Configure, PublicInfo, _ViewImports
