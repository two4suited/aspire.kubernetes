var builder = DistributedApplication.CreateBuilder(args);

var k8s = builder.AddKubernetesEnvironment("k8s")            
                 .WithProperties(k8s =>
                 {
                     k8s.HelmChartName = "aspire-kubernetes";                     
                 });

var api = builder.AddProject<Projects.aspire_kubernetes_api>("api", launchProfileName: null)
                 .WithHttpEndpoint(port: 4333, targetPort: 4333, name: "http")
                 .WithEnvironment("ASPNETCORE_URLS", "http://+:4333")                 
                 .WithReplicas(3);
                
builder.Build().Run();
