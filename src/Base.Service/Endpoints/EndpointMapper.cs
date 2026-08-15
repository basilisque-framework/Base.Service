using Basilisque.Base.API.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Basilisque.Base.Service.Endpoints;

/// <summary>
/// Provides functionality for mapping endpoints to a <see cref="WebApplication"/>.
/// </summary>
public static class EndpointMapper
{
    extension(WebApplication webApplication)
    {
        /// <summary>
        /// Maps all <see cref="IEndpointGroup"/> and <see cref="IEndpoint"/> instances to the provided <see cref="WebApplication"/> that are registered in the <see cref="IServiceProvider"/>.
        /// </summary>
        public void MapEndpoints()
        {
            var groupBuilders = mapEndpointGroups(webApplication);

            mapEndpoints(webApplication, groupBuilders);
        }
    }

    private static Dictionary<Type, IEndpointRouteBuilder> mapEndpointGroups(WebApplication webApplication)
    {
        var groupBuilders = new Dictionary<Type, IEndpointRouteBuilder>();

        var endpointGroups = webApplication.Services.GetServices<IEndpointGroup>();

        if (endpointGroups is null)
            return groupBuilders;

        var rootGroups = new List<IEndpointGroup>();
        var groupsByParent = new Dictionary<Type, List<IEndpointGroup>>();

        foreach (var group in endpointGroups)
        {
            var parentType = getFirstGenericTypeArgument(group, typeof(IEndpointGroup<>));

            if (parentType is null)
            {
                rootGroups.Add(group);
            }
            else
            {
                if (!groupsByParent.TryGetValue(parentType, out var list))
                {
                    list = [];
                    groupsByParent[parentType] = list;
                }

                list.Add(group);
            }
        }

        foreach (var group in rootGroups)
        {
            var groupBuilder = group.MapGroup(webApplication);
            groupBuilders[group.GetType()] = groupBuilder;

            mapChildGroups(group.GetType(), groupBuilder, groupsByParent, groupBuilders);
        }

        return groupBuilders;
    }

    private static void mapEndpoints(WebApplication webApplication, Dictionary<Type, IEndpointRouteBuilder> groupBuilders)
    {
        var endpoints = webApplication.Services.GetServices<IEndpoint>();

        if (endpoints is null)
            return;

        foreach (var endpoint in endpoints)
        {
            var groupType = getFirstGenericTypeArgument(endpoint, typeof(IEndpoint<>));

            if (groupType is null)
            {
                endpoint.MapEndpoint(webApplication);
                continue;
            }

            if (!groupBuilders.TryGetValue(groupType, out var groupRouteBuilder))
                throw new InvalidOperationException($"Endpoint '{endpoint.GetType().FullName}' references group '{groupType.FullName}' which is not registered as an {nameof(IEndpointGroup)}.");

            endpoint.MapEndpoint(groupRouteBuilder);
        }
    }

    private static void mapChildGroups(
        Type parentType,
        IEndpointRouteBuilder routeBuilder,
        Dictionary<Type, List<IEndpointGroup>> groupsByParent,
        Dictionary<Type, IEndpointRouteBuilder> groupBuilders
        )
    {
        if (!groupsByParent.TryGetValue(parentType, out var groups))
            return;

        foreach (var group in groups)
        {
            var groupBuilder = group.MapGroup(routeBuilder);
            groupBuilders[group.GetType()] = groupBuilder;

            mapChildGroups(group.GetType(), groupBuilder, groupsByParent, groupBuilders);
        }
    }

    private static Type? getFirstGenericTypeArgument(object instance, Type openGenericInterface)
    {
        var interfaceType = instance.GetType().GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == openGenericInterface);

        return interfaceType?.GetGenericArguments().FirstOrDefault();
    }
}
