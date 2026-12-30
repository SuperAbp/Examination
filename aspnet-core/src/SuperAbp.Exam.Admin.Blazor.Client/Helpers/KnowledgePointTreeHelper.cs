using System;
using System.Collections.Generic;
using System.Linq;
using SuperAbp.Exam.Admin.KnowledgePoints;

namespace SuperAbp.Exam.Admin.Blazor.Client.Helpers;

public sealed record KnowledgePointOption(Guid Id, string Label);

public static class KnowledgePointTreeHelper
{
    public static List<KnowledgePointOption> Flatten(IEnumerable<KnowledgePointNodeDto> nodes, int level = 0)
    {
        var result = new List<KnowledgePointOption>();
        foreach (var node in nodes)
        {
            var label = string.Concat(Enumerable.Repeat("　", level)) + node.Name;
            result.Add(new KnowledgePointOption(node.Id, label));
            if (node.Children is { Count: > 0 })
            {
                result.AddRange(Flatten(node.Children, level + 1));
            }
        }

        return result;
    }
}
