import { describe, expect, it, vi } from 'vitest';
import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import TaskCard from './TaskCard';
import { makeTask } from '../test/factories';

describe('TaskCard', () => {
  it('renders the title and priority badge', () => {
    render(<TaskCard task={makeTask({ title: 'Ship the release', priority: 'Urgent' })} />);
    expect(screen.getByTestId('task-card-title')).toHaveTextContent('Ship the release');
    expect(screen.getByTestId('priority-badge-Urgent')).toBeInTheDocument();
  });

  it('renders tags as small labels', () => {
    const task = makeTask({
      tags: [
        { id: 1, name: 'bug', color: 'red' },
        { id: 2, name: 'frontend', color: 'blue' },
      ],
    });
    render(<TaskCard task={task} />);
    expect(screen.getByText('bug')).toBeInTheDocument();
    expect(screen.getByText('frontend')).toBeInTheDocument();
  });

  it('shows subtask progress as completed/total with a progress bar', () => {
    render(<TaskCard task={makeTask({ subtaskTotal: 5, subtaskCompleted: 2 })} />);
    expect(screen.getByTestId('subtask-progress')).toHaveTextContent('2/5');
  });

  it('hides the subtask section when there are no subtasks', () => {
    render(<TaskCard task={makeTask({ subtaskTotal: 0, subtaskCompleted: 0 })} />);
    expect(screen.queryByTestId('subtask-progress')).not.toBeInTheDocument();
  });

  it('highlights an overdue due date in red (and not for Done tasks)', () => {
    const past = '2020-01-01T00:00:00Z';
    const { rerender } = render(<TaskCard task={makeTask({ dueDate: past, status: 'Todo' })} />);
    expect(screen.getByTestId('due-date')).toHaveStyle({ color: '#ff4d4f' });

    rerender(<TaskCard task={makeTask({ dueDate: past, status: 'Done' })} />);
    expect(screen.getByTestId('due-date')).not.toHaveStyle({ color: '#ff4d4f' });
  });

  it('shows "Unassigned" when there is no assignee and initials otherwise', () => {
    const { rerender } = render(<TaskCard task={makeTask()} />);
    expect(screen.getByTestId('unassigned')).toBeInTheDocument();

    rerender(<TaskCard task={makeTask({ assigneeId: 3, assigneeName: 'Ada Lovelace' })} />);
    expect(screen.queryByTestId('unassigned')).not.toBeInTheDocument();
    expect(screen.getByText('AL')).toBeInTheDocument();
  });

  it('calls onClick with the task when clicked', async () => {
    const user = userEvent.setup();
    const onClick = vi.fn();
    const task = makeTask({ title: 'Clickable' });
    render(<TaskCard task={task} onClick={onClick} />);
    await user.click(screen.getByTestId(`task-card-${task.id}`));
    expect(onClick).toHaveBeenCalledWith(task);
  });
});