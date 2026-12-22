# The web app. Build context: the repository root.
#   docker build -f src/PickAName.UI/Dockerfile --build-arg SOURCE_COMMIT=$(git rev-parse HEAD) .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Project files first, so the restore layer is cached until a dependency changes.
COPY ["Directory.Build.props", "Directory.Build.targets", "Directory.Packages.props", "global.json", "./"]
COPY ["src/PickAName.Shared/PickAName.Shared.csproj", "src/PickAName.Shared/"]
COPY ["src/PickAName.Core/PickAName.Core.csproj", "src/PickAName.Core/"]
COPY ["src/PickAName.ServiceDefaults/PickAName.ServiceDefaults.csproj", "src/PickAName.ServiceDefaults/"]
COPY ["src/PickAName.UI/PickAName.UI.csproj", "src/PickAName.UI/"]
# The RID is pinned on restore as well as publish: ReadyToRun needs a RID-specific restore, and a
# plain restore followed by a RID publish re-resolves the graph and throws this layer's cache away.
RUN dotnet restore "src/PickAName.UI/PickAName.UI.csproj" -r linux-x64 -p:PublishReadyToRun=true

# One COPY for all the sources. Per-project COPYs failed in ACR's classic builder with "failed to
# get layer ... layer does not exist": PickAName.Shared holds only its csproj, so its COPY made an
# empty layer, which that builder can't export.
COPY src/ src/

# ReadyToRun precompiles to native code: less JIT work at startup (paid on every scale-from-zero)
# and much less resident memory, since .NET maps JIT'd pages twice under W^X. It needs a RID, which
# is why it is set here and not in the csproj, where it would force a RID restore on every local build.
RUN dotnet publish "src/PickAName.UI/PickAName.UI.csproj" \
    -c Release -r linux-x64 --self-contained false --no-restore \
    -p:PublishReadyToRun=true \
    -o /app/publish

# Without this script every page draws and nothing on it works. Local builds always have it, so only
# the image can show it missing; fail here rather than in production.
RUN ls /app/publish/wwwroot/_framework/blazor.web*.js

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final

# uid 10001, not 1000: the base image ships its own user at uid 1000. No `|| true`: if the account
# cannot be created the build must fail here, not produce an image that refuses to start.
RUN groupadd --gid 10001 appuser && useradd --uid 10001 --gid appuser --create-home appuser

WORKDIR /app
COPY --from=build /app/publish .

# The commit this image was built from, served by /health/version so the deploy gate can confirm
# over public ingress that the new build is the one answering. A FILE BAKED INTO THE IMAGE, never
# an environment variable: Container Apps sets env vars per revision, so an env-var SHA would
# report the new commit while an old image was still running. Written in the last stage so a new
# commit invalidates only this one small layer.
ARG SOURCE_COMMIT=unknown
RUN printf '%s' "$SOURCE_COMMIT" > /app/BUILD_SHA && chmod 0444 /app/BUILD_SHA

EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production

USER appuser
ENTRYPOINT ["dotnet", "PickAName.UI.dll"]
