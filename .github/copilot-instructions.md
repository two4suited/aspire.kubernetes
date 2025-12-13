# Aspire on Kubernetes - AI Agent Instructions

## Project Overview
This is a .NET Aspire 13.0 distributed application using .NET 10.0, designed to run on Kubernetes. The solution follows Aspire's standard architecture pattern with an AppHost for orchestration and shared ServiceDefaults for common service configurations.

### Important Files
- **.gitignore** - Excludes generated files (`k8s-artifacts/`, `.aspire/`), build outputs (`bin/`, `obj/`), and IDE files. Always ensure `k8s-artifacts/` is in .gitignore as these are generated artifacts.

## Architecture

### Core Components
- **aspire.kubernetes.apphost** ([aspire.kubernetes.apphost/AppHost.cs](aspire.kubernetes.apphost/AppHost.cs)): Orchestration layer using `DistributedApplication.CreateBuilder(args)` pattern. This is where you define the app model - add resources (projects, containers, databases) and wire up dependencies using `.WithReference()`.
- **aspire.kubernetes.servicedefaults** ([aspire.kubernetes.servicedefaults/Extensions.cs](aspire.kubernetes.servicedefaults/Extensions.cs)): Shared library providing `AddServiceDefaults<TBuilder>()` extension method that configures:
  - OpenTelemetry (logging, metrics, tracing with OTLP export)
  - Service discovery with HTTP client defaults
  - Standard resilience handlers (retry, circuit breaker, timeout)
  - Health checks (`/health`, `/alive` endpoints in development only)

### Key Patterns
- Services reference `aspire.kubernetes.servicedefaults` and call `builder.AddServiceDefaults()` in their `Program.cs` (where builder is `IHostApplicationBuilder`)
- AppHost uses `builder.AddProject<Projects.ServiceName>()` to add .NET projects
- Use `.WithReference()` to inject connection strings and service endpoints between resources
- SDK-style projects: AppHost uses `Aspire.AppHost.Sdk/13.0.2`, services use standard .NET SDK with ServiceDefaults reference
- Kubernetes deployment: Services are containerized and orchestrated via AppHost's Kubernetes support

## Developer Workflows

### Running the Application
```bash
aspire run
```
This launches the Aspire dashboard (typically http://localhost:15000) for monitoring services, logs, traces, and distributed tracing.

Alternative: `dotnet run --project aspire.kubernetes.apphost`

### Updating Packages
```bash
# Update Aspire-specific packages
aspire update

# Check for outdated NuGet packages
dotnet tool install -g dotnet-outdated-tool  # First time only
dotnet outdated
```

### Adding New Services
1. Create service project: `dotnet new webapi -n aspire.kubernetes.apiservice`
2. Add to solution: `dotnet sln add aspire.kubernetes.apiservice`
3. Reference ServiceDefaults: `dotnet add aspire.kubernetes.apiservice reference aspire.kubernetes.servicedefaults`
4. In service's `Program.cs`: `builder.AddServiceDefaults()`
5. In AppHost's `AppHost.cs`: `builder.AddProject<Projects.aspire_kubernetes_apiservice>("apiservice")`
6. Restore dependencies: `dotnet restore`

### Adding Resources (Redis, PostgreSQL, etc.)
Use Aspire hosting packages in AppHost:
```csharp
var cache = builder.AddRedis("cache");
var db = builder.AddPostgres("postgres").AddDatabase("mydb");
builder.AddProject<Projects.ApiService>("api")
    .WithReference(cache)
    .WithReference(db);
```

## Project-Specific Conventions

### Naming
- Projects follow `aspire.kubernetes.<ComponentName>` pattern
- Resource names in AppHost use lowercase (e.g., `"cache"`, `"apiservice"`)
- Project references in AppHost use `Projects.aspire_kubernetes_<Name>` format (underscores, not dots)

### Configuration
- AppHost uses User Secrets (ID: `46906e6e-eb0b-4a97-b422-d9a0e0eedcb7`) for sensitive config
- Health checks only exposed in Development environment for security
- OTLP exporter conditionally enabled via `OTEL_EXPORTER_OTLP_ENDPOINT` environment variable

### Service Defaults Behavior
- HTTP clients automatically get resilience handlers and service discovery
- Tracing excludes `/health` and `/alive` endpoints to reduce noise
- "live" tagged health checks determine liveness; all checks determine readiness

## Technology Stack
- .NET 10.0
- Aspire AppHost SDK 13.0.2
- Aspire Hosting Kubernetes 13.0.2-preview.1.25603.5 (preview required - stable version not yet available)
- OpenTelemetry 1.13.x
- Microsoft.Extensions.ServiceDiscovery 10.0.0
- Microsoft.Extensions.Http.Resilience 10.0.0

## Kubernetes Deployment

### Install Kubernetes Integration
Use the Aspire CLI to add the Kubernetes integration:

```bash
aspire add kubernetes
```

This installs the `Aspire.Hosting.Kubernetes` NuGet package and configures your AppHost project.

### Add Kubernetes Environment to AppHost
Configure your AppHost to target Kubernetes deployment:

```csharp
var builder = DistributedApplication.CreateBuilder(args);

var k8s = builder.AddKubernetesEnvironment("k8s");

// Add your services
var api = builder.AddProject<Projects.MyApi>("api");

builder.Build().Run();
```

### Customize Kubernetes Configuration
Configure Kubernetes environment properties such as the Helm chart name:

```csharp
builder.AddKubernetesEnvironment("k8s")
       .WithProperties(k8s =>
       {
           k8s.HelmChartName = "aspire-kubernetes";
       });
```

### Generate Kubernetes Manifests
Generate Kubernetes YAML manifests and Helm charts for deployment:

```bash
# Generate all Kubernetes artifacts
aspire publish -o k8s-artifacts

# Or specify the AppHost project explicitly
aspire publish --project './aspire.kubernetes.apphost/aspire.kubernetes.apphost.csproj' -o k8s-artifacts
```

This generates:
- **Deployments/StatefulSets** for your services
- **Services** for network connectivity
- **ConfigMaps** for configuration
- **Secrets** for sensitive data
- **Helm charts** for easier deployment management

**IMPORTANT**: Never manually edit files in the `k8s-artifacts` directory. These are generated files. All configuration changes must be made in the AppHost ([aspire.kubernetes.apphost/AppHost.cs](aspire.kubernetes.apphost/AppHost.cs)) and then regenerated using `aspire publish`.

### Build Container Images
Build container images for your services using .NET's built-in container publishing (no Dockerfile required):

```bash
# Navigate to the service project directory
cd aspire.kubernetes.api

# Build the container image
dotnet publish /t:PublishContainer

# Tag the image to match the Kubernetes manifest expectations
docker tag aspire.kubernetes.api:latest api:latest
```

The `dotnet publish /t:PublishContainer` command uses the .NET SDK's built-in container building capabilities, eliminating the need for a Dockerfile.

### Deploy to Kubernetes Cluster
Deploy the application to a Kubernetes cluster using Helm:

```bash
# Create the namespace
kubectl create namespace aspire-kubernetes

# Deploy using Helm
helm install aspire-kubernetes k8s-artifacts/ --namespace aspire-kubernetes

# Verify deployment
kubectl get pods,services -n aspire-kubernetes

# If you need to restart after rebuilding images
kubectl rollout restart deployment/api-deployment -n aspire-kubernetes
```

### Cleanup
To remove the deployment:

```bash
# Uninstall the Helm release
helm uninstall aspire-kubernetes --namespace aspire-kubernetes

# Delete the namespace
kubectl delete namespace aspire-kubernetes
```

### Local Kubernetes Development
For local Kubernetes testing before deploying to production:
- **Docker Desktop** (includes Kubernetes) - recommended
- **Minikube** - lightweight local Kubernetes cluster
- **kind** - Kubernetes in Docker
- **Rancher Desktop** - alternative container platform

Note: For local development without Kubernetes, use `aspire run` which orchestrates services via DCP and Docker containers.

## Important Notes
- Always use `AddServiceDefaults()` in new services to get observability and resilience
- Don't manually configure service discovery URLs - Aspire injects them via `.WithReference()`
- Aspire's local orchestration uses DCP (Developer Control Plane) with Docker containers
- For local testing before Kubernetes deployment, use `aspire run`
- To enable Azure Monitor: uncomment code in `Extensions.cs` and set `APPLICATIONINSIGHTS_CONNECTION_STRING`
- To enable gRPC tracing: uncomment line in `ConfigureOpenTelemetry()` and add package reference
- For up-to-date Aspire documentation and examples:
  - Aspire Kubernetes Integration: https://aspire.dev/integrations/compute/kubernetes/
  - Microsoft Learn: https://learn.microsoft.com/en-us/dotnet/aspire/deployment/kubernetes-integration
  - Context7 library IDs: `/dotnet/docs-aspire` or `/websites/aspire_dev`
