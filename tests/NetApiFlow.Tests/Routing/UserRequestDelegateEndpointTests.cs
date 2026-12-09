using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Routing;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Routing;

public class UserRequestDelegateEndpointTests
{
    private static readonly RequestDelegate UserDelegate = _ => Task.CompletedTask;

    private static RouteEndpoint EndpointOf(RequestDelegate requestDelegate, params object[] metadata) =>
        new(requestDelegate, RoutePatternFactory.Parse("/route"), order: 0, new EndpointMetadataCollection(metadata), "display");

    private static RequestDelegate DelegateOfTheFramework() => new ApplicationBuilder(new ServiceCollection().BuildServiceProvider()).Build();

    [Fact]
    public void IsMappedWithAnHttpMethod_ForADelegateOfTheUserWithAVerb_IsTrue()
    {
        var endpoint = EndpointOf(UserDelegate, new HttpMethodMetadata(["GET"]));

        UserRequestDelegateEndpoint.IsMappedWithAnHttpMethod(endpoint).ShouldBeTrue();
    }

    [Fact]
    public void IsMappedWithAnHttpMethod_ForADelegateOfTheUserWithoutAVerb_IsFalse()
    {
        var endpoint = EndpointOf(UserDelegate);

        UserRequestDelegateEndpoint.IsMappedWithAnHttpMethod(endpoint).ShouldBeFalse();
    }

    [Fact]
    public void IsMappedWithAnHttpMethod_ForADelegateOfTheFrameworkWithAVerb_IsFalse()
    {
        var endpoint = EndpointOf(DelegateOfTheFramework(), new HttpMethodMetadata(["GET", "HEAD"]));

        UserRequestDelegateEndpoint.IsMappedWithAnHttpMethod(endpoint).ShouldBeFalse();
    }

    [Fact]
    public void IsMappedWithAnHttpMethod_ForADelegateOfTheFrameworkWithoutAVerb_IsFalse()
    {
        var endpoint = EndpointOf(DelegateOfTheFramework());

        UserRequestDelegateEndpoint.IsMappedWithAnHttpMethod(endpoint).ShouldBeFalse();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IsMappedWithAnHttpMethod_WhenCalledAgain_AllocatesNothing(bool delegateOfTheFramework)
    {
        var endpoint = EndpointOf(delegateOfTheFramework ? DelegateOfTheFramework() : UserDelegate, new HttpMethodMetadata(["GET"]));
        for (var warmUp = 0; warmUp < 1_000; warmUp++)
        {
            UserRequestDelegateEndpoint.IsMappedWithAnHttpMethod(endpoint);
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var call = 0; call < 10_000; call++)
        {
            UserRequestDelegateEndpoint.IsMappedWithAnHttpMethod(endpoint);
        }

        (GC.GetAllocatedBytesForCurrentThread() - before).ShouldBe(0);
    }
}
