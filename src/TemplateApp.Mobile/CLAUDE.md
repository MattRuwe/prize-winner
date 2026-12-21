# Mobile App (.NET MAUI Blazor Hybrid, Android)

> Loaded when you work in this folder. Principle: PR-SEC-17 in [`docs/principles/security.md`](../../docs/principles/security.md).

The app is Razor components in a native WebView. It talks to the web app only through
`/api/mobile/*` (`src/TemplateApp.UI/Endpoints/MobileEndpoints.cs`), with a bearer token from
`/api/auth/token`, through `Services/ApiClient.cs`. Request and response types live in
`TemplateApp.Shared`; never restate them here.

## Building and running

The project is not in `TemplateApp.CI.slnf`: the Android workload adds minutes to every build.

```bash
dotnet build src/TemplateApp.Mobile                                   # needs the maui-android workload and ANDROID_HOME
dotnet build src/TemplateApp.Mobile -t:Run                            # deploy to a running emulator
dotnet build src/TemplateApp.Mobile -p:ApiBaseUrl=https://app.example.com   # point it somewhere else
```

By default it calls `http://10.0.2.2:<UI_PORT_BASE>`: the Android emulator's address for the host
machine, on slot 0's port from `tools/project.conf`. Plain HTTP is allowed only to that address
(`Platforms/Android/Resources/xml/network_security_config.xml`).

## Rules

- A new endpoint goes in the `/api/mobile` group, which already requires a bearer token. It names
  its permission like any page (`RequireAuthorization(Permissions.X)` on top).
- The app decides nothing the server should decide. It shows what the server says.
- Release builds are signed from a gitignored `mobile-signing.props` at the repo root. Sign with a
  stable key from the first tester install: Android refuses an update signed with another key.
