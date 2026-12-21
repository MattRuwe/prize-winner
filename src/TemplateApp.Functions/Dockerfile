# The background worker. Build context: the repository root.
#   docker build -f src/TemplateApp.Functions/Dockerfile --build-arg SOURCE_COMMIT=$(git rev-parse HEAD) .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "global.json", "./"]
COPY ["src/TemplateApp.Shared/TemplateApp.Shared.csproj", "src/TemplateApp.Shared/"]
COPY ["src/TemplateApp.Core/TemplateApp.Core.csproj", "src/TemplateApp.Core/"]
COPY ["src/TemplateApp.Functions/TemplateApp.Functions.csproj", "src/TemplateApp.Functions/"]
RUN dotnet restore "src/TemplateApp.Functions/TemplateApp.Functions.csproj"

COPY src/TemplateApp.Shared/ src/TemplateApp.Shared/
COPY src/TemplateApp.Core/ src/TemplateApp.Core/
COPY src/TemplateApp.Functions/ src/TemplateApp.Functions/
RUN dotnet publish "src/TemplateApp.Functions/TemplateApp.Functions.csproj" -c Release --no-restore -o /home/site/wwwroot

FROM mcr.microsoft.com/azure-functions/dotnet-isolated:4-dotnet-isolated10.0 AS runtime

# Defaults for every %Placeholder% a binding uses. The Functions HOST resolves these from
# environment variables before the worker starts, so configuration added in Program.cs never
# reaches them; an unset placeholder means the trigger never fires, silently. Override per
# deployment with an app setting of the same name.
ENV AzureWebJobsScriptRoot=/home/site/wwwroot \
    AzureFunctionsJobHost__Logging__Console__IsEnabled=true \
    Heartbeat__Schedule="0 */30 * * * *" \
    WorkItems__QueueName="work-items"

COPY --from=build /home/site/wwwroot /home/site/wwwroot

# The commit this image was built from. A file baked into the image, never an environment
# variable: Container Apps sets env vars per revision, so an env-var SHA would report the commit
# being deployed even while an older image was still running.
ARG SOURCE_COMMIT=unknown
RUN printf '%s' "$SOURCE_COMMIT" > /home/site/BUILD_SHA && chmod 0444 /home/site/BUILD_SHA
