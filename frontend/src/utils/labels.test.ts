import { describe, expect, it } from 'vitest';
import type { ActivityAction, TaskPriority, WorkflowStatus } from '../api/types';
import { ACTIVITY_LABELS, PRIORITY_META, PRIORITIES, ROLE_COLORS, STATUS_META, STATUSES, initials } from './labels';

describe('PRIORITY_META', () => {
  it('covers every priority with a label and color', () => {
    for (const priority of PRIORITIES) {
      expect(PRIORITY_META[priority]).toBeDefined();
      expect(PRIORITY_META[priority].label).toBeTruthy();
      expect(PRIORITY_META[priority].color).toBeTruthy();
    }
  });

  it('maps Urgent to red and Low to default', () => {
    expect((PRIORITY_META['Urgent' as TaskPriority]).color).toBe('red');
    expect((PRIORITY_META['Low' as TaskPriority]).color).toBe('default');
  });
});

describe('STATUS_META', () => {
  it('covers all four workflow statuses', () => {
    for (const status of STATUSES) {
      expect(STATUS_META[status]).toBeDefined();
    }
    expect((STATUS_META['InProgress' as WorkflowStatus]).label).toBe('In Progress');
    expect((STATUS_META['Done' as WorkflowStatus]).color).toBe('green');
  });
});

describe('ACTIVITY_LABELS', () => {
  it('has a readable label for every activity action', () => {
    const actions: ActivityAction[] = [
      'WorkspaceCreated',
      'MemberAdded',
      'ProjectDeleted',
      'TaskMoved',
      'SubtaskAdded',
      'DependencyRemoved',
      'CommentAdded',
      'TagDeleted',
    ];
    for (const action of actions) {
      expect(ACTIVITY_LABELS[action]).toBeTruthy();
    }
  });

  it('uses lowercase verb phrases', () => {
    expect(ACTIVITY_LABELS.TaskCreated).toBe('created task');
    expect(ACTIVITY_LABELS.MemberRoleChanged).toBe('changed a member role');
  });
});

describe('ROLE_COLORS', () => {
  it('colors Admin gold, Member blue, Viewer default', () => {
    expect(ROLE_COLORS.Admin).toBe('gold');
    expect(ROLE_COLORS.Member).toBe('blue');
    expect(ROLE_COLORS.Viewer).toBe('default');
  });
});

describe('initials', () => {
  it('takes first and last name initials', () => {
    expect(initials('Ada Lovelace')).toBe('AL');
  });

  it('handles single-word names and empty input', () => {
    expect(initials('Grace')).toBe('GR');
    expect(initials('')).toBe('?');
  });
});