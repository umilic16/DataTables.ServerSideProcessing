using DataTables.ServerSideProcessing.Data.Enums;
using DataTables.ServerSideProcessing.EFCore;
using Microsoft.AspNetCore.Http;
using Tests.Data;
using Tests.Fixtures;

namespace Tests;

public interface ITestsSqlInjection<TFixture> where TFixture : ITestDbFixture
{
    TFixture Fixture { get; }

    // No row has this value. If it gets out of the SQL string, either all rows are returned or the query fails.
    private const string InjectionValue = """zzz\' OR 1=1 -- """;

    [Theory, Trait("Category", "SqlInjection")]
    [InlineData(FilterOperations.Equals)]
    [InlineData(FilterOperations.Contains)]
    [InlineData(FilterOperations.StartsWith)]
    [InlineData(FilterOperations.EndsWith)]
    async Task SqlInjection_TextFilter(FilterOperations operation)
    {
        var form = TestFormBuilder.Create()
                                  .AddColumn(nameof(TestEntity.StringVal), new TextFilterModel { SearchValue = InjectionValue, FilterType = operation })
                                  .Build();

        await AssertNoRowsAsync(form);
    }

    [Fact, Trait("Category", "SqlInjection")]
    async Task SqlInjection_SingleSelect()
    {
        var form = TestFormBuilder.Create()
                                  .AddColumn(nameof(TestEntity.StringVal), new SingleSelectFilterModel { SearchValue = InjectionValue })
                                  .Build();

        await AssertNoRowsAsync(form);
    }

    [Theory, Trait("Category", "SqlInjection")]
    [InlineData(InjectionValue)]
    [InlineData($"{InjectionValue},zzz")]
    async Task SqlInjection_MultiSelect(string searchValue)
    {
        var form = TestFormBuilder.Create()
                                  .AddColumn(nameof(TestEntity.StringVal), new MultiSelectFilterModel { SearchValue = searchValue })
                                  .Build();

        await AssertNoRowsAsync(form);
    }

    [Fact, Trait("Category", "SqlInjection")]
    async Task SqlInjection_GlobalFilter()
    {
        var form = TestFormBuilder.Create()
                                  .WithGlobalSearch(InjectionValue)
                                  .Build();

        await AssertNoRowsAsync(form);
    }

    private async Task AssertNoRowsAsync(IFormCollection form)
    {
        using var context = Fixture.CreateContext();

        var response = await context.TestEntities.ForDataTable(form)
                                                 .WithGlobalFilter(nameof(TestEntity.StringVal))
                                                 .BuildAsync(TestContext.Current.CancellationToken);

        Assert.NotEqual(0, response.RecordsTotal);
        Assert.Equal(0, response.RecordsFiltered);
    }
}
