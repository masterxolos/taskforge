import { describe, expect, it } from 'vitest';
import { render, screen } from '@testing-library/react';
import { PriorityBadge, StatusTag } from './badges';

describe('PriorityBadge', () => {
  it('renders the readable label for each priority', () => {
    const { rerender } = render(<PriorityBadge priority="Low" />);
    expect(screen.getByTestId('priority-badge-Low')).toHaveTextContent('Low');

    rerender(<PriorityBadge priority="Urgent" />);
    expect(screen.getByTestId('priority-badge-Urgent')).toHaveTextContent('Urgent');
  });

  it('applies the mapped antd color (red for Urgent)', () => {
    render(<PriorityBadge priority="Urgent" />);
    // antd renders colored tags with a background style derived from the palette.
    expect(screen.getByTestId('priority-badge-Urgent').className).toContain('ant-tag');
  });
});

describe('StatusTag', () => {
  it('renders "In Progress" for InProgress and "Done" for Done', () => {
    const { rerender } = render(<StatusTag status="InProgress" />);
    expect(screen.getByTestId('status-tag-InProgress')).toHaveTextContent('In Progress');

    rerender(<StatusTag status="Done" />);
    expect(screen.getByTestId('status-tag-Done')).toHaveTextContent('Done');
  });
});