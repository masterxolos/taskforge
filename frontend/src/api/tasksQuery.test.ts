import { describe, expect, it } from 'vitest';
import { buildTaskQuery } from './tasks';

describe('buildTaskQuery', () => {
  it('always includes projectId', () => {
    const qs = buildTaskQuery({ projectId: 42 });
    const params = new URLSearchParams(qs);
    expect(params.get('projectId')).toBe('42');
  });

  it('repeats array parameters so ASP.NET Core binds them (status/priority/tagIds)', () => {
    const qs = buildTaskQuery({
      projectId: 1,
      status: ['Todo', 'InProgress'],
      priority: ['High', 'Urgent'],
      tagIds: [3, 7],
    });
    const params = new URLSearchParams(qs);
    expect(params.getAll('status')).toEqual(['Todo', 'InProgress']);
    expect(params.getAll('priority')).toEqual(['High', 'Urgent']);
    expect(params.getAll('tagIds')).toEqual(['3', '7']);
  });

  it('omits empty filters and nullish assignee so backend defaults apply', () => {
    const qs = buildTaskQuery({ projectId: 1, status: [], priority: [], tagIds: [], assigneeId: null });
    const params = new URLSearchParams(qs);
    expect(params.has('status')).toBe(false);
    expect(params.has('priority')).toBe(false);
    expect(params.has('tagIds')).toBe(false);
    expect(params.has('assigneeId')).toBe(false);
  });

  it('trims the search term and includes sorting/pagination', () => {
    const qs = buildTaskQuery({
      projectId: 1,
      search: '  login bug  ',
      sortBy: 'DueDate',
      sortDir: 'Desc',
      page: 2,
      pageSize: 50,
      assigneeId: 9,
    });
    const params = new URLSearchParams(qs);
    expect(params.get('search')).toBe('login bug');
    expect(params.get('sortBy')).toBe('DueDate');
    expect(params.get('sortDir')).toBe('Desc');
    expect(params.get('page')).toBe('2');
    expect(params.get('pageSize')).toBe('50');
    expect(params.get('assigneeId')).toBe('9');
  });

  it('drops whitespace-only search terms', () => {
    const qs = buildTaskQuery({ projectId: 1, search: '   ' });
    expect(new URLSearchParams(qs).has('search')).toBe(false);
  });
});