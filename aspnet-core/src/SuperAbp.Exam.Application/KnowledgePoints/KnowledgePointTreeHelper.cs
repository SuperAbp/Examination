using System;
using System.Collections.Generic;
using System.Linq;
using SuperAbp.Exam.QuestionManagement.QuestionBanks;

namespace SuperAbp.Exam.KnowledgePoints;

internal static class KnowledgePointTreeHelper
{
    public static List<Guid> CollectSubtreeIds(
        IReadOnlyList<KnowledgePoint> knowledgePoints,
        Guid rootKnowledgePointId)
    {
        if (knowledgePoints.All(kp => kp.Id != rootKnowledgePointId))
        {
            return [];
        }

        Dictionary<Guid, List<Guid>> childrenByParent = knowledgePoints
            .Where(kp => kp.ParentId.HasValue)
            .GroupBy(kp => kp.ParentId!.Value)
            .ToDictionary(g => g.Key, g => g.Select(kp => kp.Id).ToList());

        HashSet<Guid> result = [];
        Queue<Guid> queue = new();
        queue.Enqueue(rootKnowledgePointId);
        while (queue.Count > 0)
        {
            Guid current = queue.Dequeue();
            if (!result.Add(current))
            {
                continue;
            }

            if (childrenByParent.TryGetValue(current, out var children))
            {
                foreach (Guid childId in children)
                {
                    queue.Enqueue(childId);
                }
            }
        }

        return result.ToList();
    }

    public static List<QuestionBankKnowledgePointNodeDto> BuildPrunedTree(
        IReadOnlyList<KnowledgePoint> knowledgePoints,
        IReadOnlyDictionary<Guid, HashSet<Guid>> directQuestionIdsByKp)
    {
        if (knowledgePoints.Count == 0 || directQuestionIdsByKp.Count == 0)
        {
            return [];
        }

        Dictionary<Guid, List<KnowledgePoint>> childrenByParent = knowledgePoints
            .GroupBy(kp => kp.ParentId ?? Guid.Empty)
            .ToDictionary(g => g.Key, g => g.ToList());

        (List<QuestionBankKnowledgePointNodeDto> nodes, _) = BuildNodes(
            Guid.Empty,
            childrenByParent,
            directQuestionIdsByKp);

        return nodes;
    }

    private static (List<QuestionBankKnowledgePointNodeDto> Nodes, HashSet<Guid> SubtreeQuestionIds) BuildNodes(
        Guid parentId,
        Dictionary<Guid, List<KnowledgePoint>> childrenByParent,
        IReadOnlyDictionary<Guid, HashSet<Guid>> directQuestionIdsByKp)
    {
        if (!childrenByParent.TryGetValue(parentId, out var children))
        {
            return ([], []);
        }

        List<QuestionBankKnowledgePointNodeDto> nodes = [];
        HashSet<Guid> allSubtreeQuestionIds = [];

        foreach (KnowledgePoint kp in children)
        {
            (List<QuestionBankKnowledgePointNodeDto> childNodes, HashSet<Guid> childQuestionIds) = BuildNodes(
                kp.Id,
                childrenByParent,
                directQuestionIdsByKp);

            HashSet<Guid> nodeQuestionIds = new(childQuestionIds);
            if (directQuestionIdsByKp.TryGetValue(kp.Id, out var directIds))
            {
                nodeQuestionIds.UnionWith(directIds);
            }

            if (nodeQuestionIds.Count == 0)
            {
                continue;
            }

            nodes.Add(new QuestionBankKnowledgePointNodeDto
            {
                Id = kp.Id,
                ParentId = kp.ParentId,
                Name = kp.Name,
                QuestionCount = nodeQuestionIds.Count,
                TrainedCount = 0,
                Children = childNodes
            });

            allSubtreeQuestionIds.UnionWith(nodeQuestionIds);
        }

        return (nodes, allSubtreeQuestionIds);
    }
}
