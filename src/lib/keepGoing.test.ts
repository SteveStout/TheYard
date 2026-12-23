import { describe, expect, it } from 'vitest';
import { KEEP_GOING, KEEP_GOING_DOORS, keepGoingRow, keepGoingTile } from './keepGoing';

describe('the Keep going row (ADR: One layout on every page, decision 6)', () => {
  it('draws three doors on each page, never the page the reader is on, and none on home', () => {
    expect(KEEP_GOING).toBe('Keep going');
    expect(KEEP_GOING_DOORS).toEqual({
      review: ['recommendations', 'author', 'blog'],
      about: ['review', 'recommendations', 'blog'],
      blog: ['review', 'author', 'recommendations'],
      post: ['review', 'author', 'recommendations'],
      recommendations: ['review', 'author', 'blog'],
      stack: ['review', 'author', 'blog'],
    });
  });

  it('says what the home page’s Start here doors say for Check my work and About Steven', () => {
    const none = { recommendations: null, posts: null };
    expect(keepGoingTile('review', none)).toMatchObject({
      title: 'Check my work',
      line: 'Two minutes on the running system: how I ship with AI and keep the quality measured.',
      chip: '2 min',
      href: '/?view=review',
    });
    expect(keepGoingTile('author', none)).toMatchObject({
      title: 'About Steven',
      line: 'Staff .NET engineer, twelve years full stack, seven fully remote.',
      chip: '3 min',
      href: '/?view=about',
    });
    expect(keepGoingTile('author', none).photo?.alt).toBe('Steven Stout');
  });

  it('carries the counts the page holds, and before they land reads without them and draws no chip', () => {
    const read = keepGoingRow('review', { recommendations: 13, posts: 1032 });
    expect(read.map((door) => [door.title, door.line, door.chip])).toEqual([
      [
        'Recommendations',
        '13 recommendations by name, each one on the writer’s own LinkedIn page.',
        '13',
      ],
      [
        'About Steven',
        'Staff .NET engineer, twelve years full stack, seven fully remote.',
        '3 min',
      ],
      ['Blog', '1,032 engineering posts, with the code.', '1,032 posts'],
    ]);
    for (const counts of [
      { recommendations: null, posts: null },
      { recommendations: 0, posts: 0 },
    ]) {
      const unread = keepGoingRow('review', counts);
      expect(unread[0]).toMatchObject({
        line: 'Recommendations by name, each one on the writer’s own LinkedIn page.',
        chip: null,
      });
      expect(unread[2]).toMatchObject({ line: 'Engineering posts, with the code.', chip: null });
    }
  });
});
