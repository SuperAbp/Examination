import { QuestionBankKnowledgePointNodeDto } from '@proxy/question-management/question-banks/models';
import { QuestionDetailDto } from '@proxy/question-management/questions/models';
import { OfflineKnowledgePointRecord } from './offline-db';

export function flattenKnowledgePointTree(
  questionBankId: string,
  nodes: QuestionBankKnowledgePointNodeDto[],
): OfflineKnowledgePointRecord[] {
  const result: OfflineKnowledgePointRecord[] = [];
  let order = 0;

  const visit = (items: QuestionBankKnowledgePointNodeDto[], parentId?: string) => {
    for (const item of items) {
      result.push({
        id: item.id,
        questionBankId,
        parentId: item.parentId ?? parentId,
        name: item.name,
        order: order++,
      });
      if (item.children?.length) {
        visit(item.children, item.id);
      }
    }
  };

  visit(nodes);
  return result;
}

export function buildKnowledgePointTree(
  records: OfflineKnowledgePointRecord[],
  questions: QuestionDetailDto[],
  trainedQuestionIds: ReadonlySet<string>,
): QuestionBankKnowledgePointNodeDto[] {
  if (records.length === 0) {
    return [];
  }

  const sorted = [...records].sort((a, b) => a.order - b.order);
  const recordById = new Map(sorted.map(r => [r.id, r]));
  const childrenByParent = new Map<string, OfflineKnowledgePointRecord[]>();
  const roots: OfflineKnowledgePointRecord[] = [];

  for (const record of sorted) {
    if (record.parentId && recordById.has(record.parentId)) {
      const list = childrenByParent.get(record.parentId) ?? [];
      list.push(record);
      childrenByParent.set(record.parentId, list);
    } else {
      roots.push(record);
    }
  }

  const directQuestionsByKp = new Map<string, Set<string>>();
  for (const question of questions) {
    if (!question.id || !question.knowledgePointIds?.length) {
      continue;
    }
    for (const kpId of question.knowledgePointIds) {
      let set = directQuestionsByKp.get(kpId);
      if (!set) {
        set = new Set<string>();
        directQuestionsByKp.set(kpId, set);
      }
      set.add(question.id);
    }
  }

  const buildNode = (
    record: OfflineKnowledgePointRecord,
  ): { node: QuestionBankKnowledgePointNodeDto; questionIds: Set<string> } => {
    const childRecords = childrenByParent.get(record.id) ?? [];
    const subtreeQuestionIds = new Set<string>(directQuestionsByKp.get(record.id) ?? []);
    const children: QuestionBankKnowledgePointNodeDto[] = [];

    for (const childRecord of childRecords) {
      const childBuilt = buildNode(childRecord);
      children.push(childBuilt.node);
      for (const qId of childBuilt.questionIds) {
        subtreeQuestionIds.add(qId);
      }
    }

    let trainedCount = 0;
    for (const qId of subtreeQuestionIds) {
      if (trainedQuestionIds.has(qId)) {
        trainedCount++;
      }
    }

    return {
      node: {
        id: record.id,
        parentId: record.parentId,
        name: record.name,
        questionCount: subtreeQuestionIds.size,
        trainedCount,
        children,
      },
      questionIds: subtreeQuestionIds,
    };
  };

  return roots.map(root => buildNode(root).node);
}

export function collectKnowledgePointSubtreeIds(
  records: OfflineKnowledgePointRecord[],
  rootId: string,
): Set<string> {
  const byId = new Set(records.map(r => r.id));
  if (!byId.has(rootId)) {
    return new Set<string>();
  }

  const childrenByParent = new Map<string, string[]>();
  for (const record of records) {
    if (!record.parentId) {
      continue;
    }
    const list = childrenByParent.get(record.parentId) ?? [];
    list.push(record.id);
    childrenByParent.set(record.parentId, list);
  }

  const subtree = new Set<string>([rootId]);
  const queue: string[] = [rootId];
  while (queue.length > 0) {
    const current = queue.shift()!;
    for (const childId of childrenByParent.get(current) ?? []) {
      if (!subtree.has(childId)) {
        subtree.add(childId);
        queue.push(childId);
      }
    }
  }

  return subtree;
}

export function findKnowledgePointName(
  nodes: QuestionBankKnowledgePointNodeDto[],
  targetId: string,
): string | undefined {
  for (const node of nodes) {
    if (node.id === targetId) {
      return node.name;
    }
    if (node.children?.length) {
      const found = findKnowledgePointName(node.children, targetId);
      if (found) {
        return found;
      }
    }
  }
  return undefined;
}

export function buildPrunedKnowledgePointTree(
  records: OfflineKnowledgePointRecord[],
  questions: QuestionDetailDto[],
): QuestionBankKnowledgePointNodeDto[] {
  const fullTree = buildKnowledgePointTree(records, questions, new Set<string>());
  const prune = (
    nodes: QuestionBankKnowledgePointNodeDto[],
  ): QuestionBankKnowledgePointNodeDto[] =>
    nodes
      .filter(node => node.questionCount > 0)
      .map(node => ({
        ...node,
        children: prune(node.children ?? []),
      }));
  return prune(fullTree);
}

export interface KnowledgePointSelectOption {
  id: string;
  name: string;
  label: string;
  depth: number;
  questionCount: number;
}

export function flattenKnowledgePointSelectOptions(
  nodes: QuestionBankKnowledgePointNodeDto[],
): KnowledgePointSelectOption[] {
  const result: KnowledgePointSelectOption[] = [];
  const visit = (items: QuestionBankKnowledgePointNodeDto[], depth: number) => {
    for (const item of items) {
      const prefix = depth > 0 ? `${'　'.repeat(depth)}└ ` : '';
      result.push({
        id: item.id,
        name: item.name,
        label: `${prefix}${item.name} (${item.questionCount})`,
        depth,
        questionCount: item.questionCount,
      });
      if (item.children?.length) {
        visit(item.children, depth + 1);
      }
    }
  };
  visit(nodes, 0);
  return result;
}
