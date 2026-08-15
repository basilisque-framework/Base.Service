using Basilisque.Base.API.Endpoints;
using Basilisque.Base.Service.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Basilisque.Base.Service.Unit.Tests.Endpoints;

public class EndpointMapperTests
{
    [Test]
    public void MapEndpoints_MapsRootGroupsAndUngroupedEndpointsToWebApplication()
    {
        var rootGroup = new RootGroup();
        var endpoint = new UngroupedEndpoint();

        var webApplication = createWebApplication(services =>
        {
            services.AddSingleton<IEndpointGroup>(rootGroup);
            services.AddSingleton<IEndpoint>(endpoint);
        });

        webApplication.MapEndpoints();

        ensure(rootGroup.MapCalls == 1, "Expected root group to be mapped exactly once.");
        ensure(ReferenceEquals(rootGroup.LastRouteBuilder, webApplication), "Expected root group to be mapped on the web application.");

        ensure(endpoint.MapCalls == 1, "Expected ungrouped endpoint to be mapped exactly once.");
        ensure(ReferenceEquals(endpoint.LastRouteBuilder, webApplication), "Expected ungrouped endpoint to be mapped on the web application.");
    }

    [Test]
    public void MapEndpoints_MapsNestedGroupsAndGroupedEndpointsToChildGroupBuilder()
    {
        var rootGroup = new RootGroup();
        var childGroup = new ChildGroup();
        var endpoint = new ChildGroupedEndpoint();

        var webApplication = createWebApplication(services =>
        {
            services.AddSingleton<IEndpointGroup>(rootGroup);
            services.AddSingleton<IEndpointGroup>(childGroup);
            services.AddSingleton<IEndpoint>(endpoint);
        });

        webApplication.MapEndpoints();

        ensure(rootGroup.MapCalls == 1, "Expected root group to be mapped exactly once.");
        ensure(childGroup.MapCalls == 1, "Expected child group to be mapped exactly once.");
        ensure(ReferenceEquals(childGroup.LastRouteBuilder, rootGroup.ReturnedRouteBuilder), "Expected child group to be mapped using the root group builder.");

        ensure(endpoint.MapCalls == 1, "Expected grouped endpoint to be mapped exactly once.");
        ensure(ReferenceEquals(endpoint.LastRouteBuilder, childGroup.ReturnedRouteBuilder), "Expected grouped endpoint to be mapped using the child group builder.");
    }

    [Test]
    public void MapEndpoints_ThrowsWhenEndpointReferencesMissingGroup()
    {
        var endpoint = new MissingGroupEndpoint();

        var webApplication = createWebApplication(services =>
        {
            services.AddSingleton<IEndpoint>(endpoint);
        });

        try
        {
            webApplication.MapEndpoints();
            throw new InvalidOperationException("Expected an InvalidOperationException when endpoint group is missing.");
        }
        catch (InvalidOperationException exception)
        {
            ensure(exception.Message.Contains(typeof(MissingGroupEndpoint).FullName!, StringComparison.Ordinal), "Expected exception message to include endpoint type.");
            ensure(exception.Message.Contains(typeof(UnregisteredGroup).FullName!, StringComparison.Ordinal), "Expected exception message to include missing group type.");
        }
    }

    private static WebApplication createWebApplication(Action<IServiceCollection> configureServices)
    {
        var builder = WebApplication.CreateBuilder();
        configureServices(builder.Services);

        return builder.Build();
    }

    private static void ensure(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    public sealed class RootGroup : IEndpointGroup
    {
        public int MapCalls { get; private set; }

        public IEndpointRouteBuilder? LastRouteBuilder { get; private set; }

        public IEndpointRouteBuilder? ReturnedRouteBuilder { get; private set; }

        public RouteGroupBuilder MapGroup(IEndpointRouteBuilder routeBuilder)
        {
            MapCalls++;
            LastRouteBuilder = routeBuilder;
            ReturnedRouteBuilder = routeBuilder.MapGroup("/root");

            return (RouteGroupBuilder)ReturnedRouteBuilder;
        }
    }

    public sealed class ChildGroup : IEndpointGroup<RootGroup>
    {
        public int MapCalls { get; private set; }

        public IEndpointRouteBuilder? LastRouteBuilder { get; private set; }

        public IEndpointRouteBuilder? ReturnedRouteBuilder { get; private set; }

        public RouteGroupBuilder MapGroup(IEndpointRouteBuilder routeBuilder)
        {
            MapCalls++;
            LastRouteBuilder = routeBuilder;
            ReturnedRouteBuilder = routeBuilder.MapGroup("/child");

            return (RouteGroupBuilder)ReturnedRouteBuilder;
        }
    }

    public sealed class UngroupedEndpoint : IEndpoint
    {
        public int MapCalls { get; private set; }

        public IEndpointRouteBuilder? LastRouteBuilder { get; private set; }

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder routeBuilder)
        {
            MapCalls++;
            LastRouteBuilder = routeBuilder;

            return routeBuilder.MapGet("/ungrouped", () => "ok");
        }
    }

    public sealed class ChildGroupedEndpoint : IEndpoint<ChildGroup>
    {
        public int MapCalls { get; private set; }

        public IEndpointRouteBuilder? LastRouteBuilder { get; private set; }

        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder routeBuilder)
        {
            MapCalls++;
            LastRouteBuilder = routeBuilder;

            return routeBuilder.MapGet("/child-endpoint", () => "ok");
        }
    }

    public sealed class MissingGroupEndpoint : IEndpoint<UnregisteredGroup>
    {
        public RouteHandlerBuilder MapEndpoint(IEndpointRouteBuilder routeBuilder)
        {
            return routeBuilder.MapGet("/missing-group", () => "ok");
        }
    }

    public sealed class UnregisteredGroup : IEndpointGroup
    {
        public RouteGroupBuilder MapGroup(IEndpointRouteBuilder routeBuilder)
        {
            return routeBuilder.MapGroup("/unregistered");
        }
    }
}
