using AspNetCoreOpenAI.Services;

namespace AspNetCoreOpenAI.Tests.Services;

public class TokenUsageTests
{
    [Fact]
    public void TotalTokens_SumOfPromptAndCompletion()
    {
        var usage = new TokenUsage
        {
            PromptTokens = 50,
            CompletionTokens = 150
        };

        Assert.Equal(200, usage.TotalTokens);
    }

    [Fact]
    public void EstimatedCost_ZeroTokens_ZeroCost()
    {
        var usage = new TokenUsage
        {
            PromptTokens = 0,
            CompletionTokens = 0
        };

        Assert.Equal(0m, usage.EstimatedCostUsd);
    }

    [Fact]
    public void EstimatedCost_CalculatesCorrectly()
    {
        // 1000 prompt tokens @ $2.50/1M = $0.0025
        // 500 completion tokens @ $10.00/1M = $0.005
        // Total = $0.0075
        var usage = new TokenUsage
        {
            PromptTokens = 1000,
            CompletionTokens = 500
        };

        Assert.Equal(0.0075m, usage.EstimatedCostUsd);
    }
}
