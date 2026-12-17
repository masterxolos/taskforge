import { describe, expect, it } from 'vitest';
import type { TaskPriority, WorkflowStatus } from '../api/types';
import { PRIORITY_META, PRIORITIES, ROLE_COLORS, STATUS_META, STATUSES, initials } from './labels';

describe('PRIORITY_META', () => {
  it('covers every priority with a color', () => {
    for (const priority of PRIORITIES) {
      expect(PRIORITY_META[priority]).toBeDefined();
      expect(PRIORITY_META[priority].color).toBeTruthy();
    }
  });

  it('maps Urgent to red and Low to default', () => {
    expect((PRIORITY_META['Urgent' as TaskPriority]).color).toBe('red');
    expect((PRIORITY_META['Low' as TaskPriority]).color).toBe('default');
  });
});

describe('STATUS_META', () => {
  it('covers all four workflow statuses with colors', () => {
    for (const status of STATUSES) {
      expect(STATUS_META[status]).toBeDefined();
      expect(STATUS_META[status].color).toBeTruthy();
    }
    expect((STATUS_META['Done' as WorkflowStatus]).color).toBe('green');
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