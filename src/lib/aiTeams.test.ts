import { describe, expect, it } from 'vitest';
import { docSlug } from '../library/addresses';
import { AI_TEAMS, AI_TEAMS_DOOR, AI_TEAMS_ID } from './aiTeams';

describe('Where teams are heading (A1, aiteams1128)', () => {
  it('holds the words the design prints, with no em dash in any of them', () => {
    expect(AI_TEAMS.title).toBe('Where teams are heading');
    expect(AI_TEAMS.heading).toBe(
      'AI writes more of the code. Someone still has to own what ships.'
    );
    expect(AI_TEAMS.lede).toContain(
      'That moves the senior job toward architecture and technical ownership'
    );
    expect(AI_TEAMS.bullets[1]).toContain('hit 82 per cent and moved the work to the store');
    expect(AI_TEAMS.panel.facts).toHaveLength(4);
    expect(JSON.stringify({ AI_TEAMS, AI_TEAMS_DOOR })).not.toContain(String.fromCodePoint(0x2014));
  });

  it("opens Built with AI under that document's own label, at an address made from its slug", () => {
    expect(AI_TEAMS_DOOR.href).toBe(`/?doc=${docSlug('builtWithAi')}`);
    expect(AI_TEAMS_DOOR.href).toBe('/?doc=built-with-ai');
    expect(AI_TEAMS_DOOR.label).toBe('What the AI wrote, what I decided');
    expect(AI_TEAMS_ID).toBe('ai-teams');
  });
});
