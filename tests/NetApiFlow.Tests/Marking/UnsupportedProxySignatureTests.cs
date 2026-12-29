using Microsoft.Extensions.DependencyInjection;
using NetApiFlow.Marking;
using Shouldly;
using Xunit;

namespace NetApiFlow.Tests.Marking;

public class UnsupportedProxySignatureTests
{
    public ref struct Cursor
    {
        public int Position { get; set; }
    }

    public interface ISpanService
    {
        int Count(Span<byte> bytes);

        string Neighbor();
    }

    public sealed class SpanService : ISpanService
    {
        public int Count(Span<byte> bytes) => bytes.Length;

        public string Neighbor() => "ok";
    }

    public interface IInSpanService
    {
        int Count(in ReadOnlySpan<char> text);
    }

    public sealed class InSpanService : IInSpanService
    {
        public int Count(in ReadOnlySpan<char> text) => text.Length;
    }

    public interface ICursorService
    {
        int Read(Cursor cursor);
    }

    public sealed class CursorService : ICursorService
    {
        public int Read(Cursor cursor) => cursor.Position;
    }

    public interface ISpanReturnService
    {
        ReadOnlySpan<char> Name();
    }

    public sealed class SpanReturnService : ISpanReturnService
    {
        public ReadOnlySpan<char> Name() => "abc";
    }

    public interface IRefReturnService
    {
        ref int First();
    }

    public sealed class RefReturnService : IRefReturnService
    {
        private int _value = 7;

        public ref int First() => ref _value;
    }

    public unsafe interface IPointerService
    {
        int Read(int* value);
    }

    public sealed unsafe class PointerService : IPointerService
    {
        public int Read(int* value) => *value;
    }

    public interface IParentOperations
    {
        string FromParent();
    }

    public interface IChildService : IParentOperations
    {
        string FromChild();
    }

    public sealed class ChildService : IChildService
    {
        public string FromParent() => "parent";

        public string FromChild() => "child";
    }

    public interface IStaticMemberService
    {
        static abstract int Kind();

        string Run();
    }

    public sealed class StaticMemberService : IStaticMemberService
    {
        public static int Kind() => 1;

        public string Run() => "ran";
    }

#if NET9_0_OR_GREATER
    public interface IAllowsRefStructService
    {
        int Count<T>(T value)
            where T : allows ref struct;
    }

    public sealed class AllowsRefStructService : IAllowsRefStructService
    {
        public int Count<T>(T value)
            where T : allows ref struct => 1;
    }

    [Theory]
    [InlineData(Marking.Add)]
    [InlineData(Marking.Decorate)]
    [InlineData(Marking.Convention)]
    public void AGenericMethodThatAllowsARefStruct_StillAnswersForASpan(Marking marking)
    {
        var service = Register<IAllowsRefStructService, AllowsRefStructService>(marking).GetRequiredService<IAllowsRefStructService>();

        service.Count<ReadOnlySpan<char>>("abc").ShouldBe(1);
    }
#endif

    public interface IOrdinaryService
    {
        int Length { get; }

        string Defaulted() => "default";

        void Grow(ref int value);

        int Count(ReadOnlyMemory<byte> bytes);

        IAsyncEnumerable<int> Numbers();
    }

    public sealed class OrdinaryService : IOrdinaryService
    {
        public int Length => 3;

        public void Grow(ref int value) => value++;

        public int Count(ReadOnlyMemory<byte> bytes) => bytes.Length;

        public async IAsyncEnumerable<int> Numbers()
        {
            await Task.Yield();
            yield return 1;
        }
    }

    public enum Marking
    {
        Add,
        Decorate,
        Convention,
    }

    private static IServiceProvider Register<TInterface, TImplementation>(Marking marking)
        where TInterface : class
        where TImplementation : class, TInterface
    {
        var services = new ServiceCollection();
        if (marking == Marking.Add)
        {
            services.AddFlowTracked<TInterface, TImplementation>(ComponentType.Service);
        }
        else
        {
            services.AddScoped<TInterface, TImplementation>();
            if (marking == Marking.Decorate)
            {
                services.DecorateFlowTracked(type => type == typeof(TImplementation));
            }
            else
            {
                FlowTrackedServiceCollectionExtensions.TrackFlowByConventionOf(services, null, typeof(TImplementation).Assembly);
            }
        }

        return services.BuildServiceProvider().CreateScope().ServiceProvider;
    }

    [Theory]
    [InlineData(Marking.Add)]
    [InlineData(Marking.Decorate)]
    [InlineData(Marking.Convention)]
    public unsafe void MethodsTheProxyCannotCall_StillAnswer(Marking marking)
    {
        var spanService = Register<ISpanService, SpanService>(marking).GetRequiredService<ISpanService>();
        spanService.Count(new byte[2]).ShouldBe(2);
        spanService.Neighbor().ShouldBe("ok");

        Register<IInSpanService, InSpanService>(marking).GetRequiredService<IInSpanService>().Count("abcd").ShouldBe(4);
        Register<ICursorService, CursorService>(marking).GetRequiredService<ICursorService>().Read(new Cursor { Position = 5 }).ShouldBe(5);
        Register<ISpanReturnService, SpanReturnService>(marking).GetRequiredService<ISpanReturnService>().Name().Length.ShouldBe(3);
        Register<IRefReturnService, RefReturnService>(marking).GetRequiredService<IRefReturnService>().First().ShouldBe(7);

        var number = 9;
        Register<IPointerService, PointerService>(marking).GetRequiredService<IPointerService>().Read(&number).ShouldBe(9);

        var childService = Register<IChildService, ChildService>(marking).GetRequiredService<IChildService>();
        childService.FromParent().ShouldBe("parent");
        childService.FromChild().ShouldBe("child");
    }

    [Theory]
    [InlineData(Marking.Decorate)]
    [InlineData(Marking.Convention)]
    public void AnInterfaceWithAStaticAbstractMember_StillAnswers(Marking marking)
    {
        var services = new ServiceCollection();
        services.AddScoped(typeof(IStaticMemberService), typeof(StaticMemberService));
        if (marking == Marking.Decorate)
        {
            services.DecorateFlowTracked(type => type == typeof(StaticMemberService));
        }
        else
        {
            FlowTrackedServiceCollectionExtensions.TrackFlowByConventionOf(services, null, typeof(StaticMemberService).Assembly);
        }

        var service = (IStaticMemberService)services.BuildServiceProvider().CreateScope().ServiceProvider.GetRequiredService(typeof(IStaticMemberService));

        service.Run().ShouldBe("ran");
        (service is FlowInterceptorProxy).ShouldBe(Environment.Version.Major >= 10);
    }

    [Theory]
    [InlineData(Marking.Add)]
    [InlineData(Marking.Decorate)]
    [InlineData(Marking.Convention)]
    public void AnInterfaceTheProxyCanImplement_KeepsItsSteps(Marking marking)
    {
        var service = Register<IOrdinaryService, OrdinaryService>(marking).GetRequiredService<IOrdinaryService>();

        service.ShouldBeAssignableTo<FlowInterceptorProxy>();
        var value = 1;
        service.Grow(ref value);
        value.ShouldBe(2);
        service.Length.ShouldBe(3);
        service.Defaulted().ShouldBe("default");
        service.Count(new byte[4]).ShouldBe(4);
    }
}
