import { describe, expect, it } from 'vitest';
import {
  type BoxLiveCard,
  type BoxLiveReport,
  type BoxLiveSample,
  clockWords,
  gpuAsOf,
  isStale,
  LIVE_BOX,
  livePanels,
  networkTop,
  rateWords,
  shareOf,
  shouldPoll,
} from './boxLive';

const NOW = Date.parse('2026-11-07T22:00:00Z');

const sample = (secondsAgo: number, load = 30, inBps = 17_300): BoxLiveSample => ({
  at: new Date(NOW - secondsAgo * 1000).toISOString(),
  cores: [load, load + 1, load + 2, load + 3],
  memory_used_b: 8_500_000_000,
  memory_total_b: 33_600_000_000,
  swap_used_b: 0,
  swap_total_b: 2_100_000_000,
  nets: [
    { name: 'enp8s0', in_bps: inBps, out_bps: 722_800 },
    { name: 'lo', in_bps: 9_000_000, out_bps: 9_000_000 },
  ],
  gpus: [
    { index: 0, load: 3 },
    { index: 1, load: 2 },
  ],
});

const report = (samples: BoxLiveSample[], silent: number | null = 1): BoxLiveReport => ({
  as_of_ms: NOW,
  cadence_seconds: 2,
  silent_seconds: silent,
  samples,
});

describe('the box live panels (ADR: The box reports itself)', () => {
  it('asks for the ring only while the card is open and the tab is in view', () => {
    expect(shouldPoll(true, 'visible')).toBe(true);
    expect(shouldPoll(true, 'hidden')).toBe(false);
    expect(shouldPoll(false, 'visible')).toBe(false);
  });

  it('reads blue past ten seconds of silence, and before the box has posted at all', () => {
    expect(isStale(report([sample(0)], 4))).toBe(false);
    expect(isStale(report([sample(0)], 11))).toBe(true);
    expect(isStale(report([], null))).toBe(true);
    expect(isStale(null)).toBe(true);
  });

  it('draws four panels with the newest figures in each title line', () => {
    const panels = livePanels(report([sample(4, 20), sample(2, 25), sample(0, 26.8)]));

    expect(panels.map((panel) => panel.key)).toEqual(['cores', 'memory', 'network', 'gpus']);
    expect(panels[0].figures).toBe('26.8 · 27.8 · 28.8 · 29.8 %');
    expect(panels[0].lines.map((line) => line.name)).toEqual(['CPU1', 'CPU2', 'CPU3', 'CPU4']);
    expect(panels[1].figures).toBe('25.3 % · swap 0 %');
    expect(panels[2].figures).toBe('in 16.9 KiB/s · out 705.9 KiB/s');
    expect(panels[3].figures).toBe('GPU 0 3 % · GPU 1 2 %');
    expect(panels[3].lines.map((line) => line.name)).toEqual(['GPU 0', 'GPU 1']);
  });

  it('hands each line its own figure beside the joined string, so the page never splits a sentence', () => {
    const [cores, memory, network] = livePanels(report([sample(4, 20), sample(0, 26.8)]));
    expect(memory.lines.map((l) => l.figure)).toEqual(
      memory.figures.replace(/^/, 'memory ').split(' · ')
    );
    expect(network.lines.map((l) => l.figure?.split(' ')[0])).toEqual(['in', 'out']);
    expect(cores.lines.every((l) => l.figure === undefined)).toBe(true);
    expect(livePanels(report([], null))[1].lines.every((l) => l.figure === undefined)).toBe(true);
  });

  it('names each GPU by the role the server gives it, found by UUID whatever its index', () => {
    const HOT = 'GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91';
    const STEADY = 'GPU-c4c738be-b518-0d74-66d4-73ac84e906e9';
    const read = NOW - 12_000;
    const busy = (secondsAgo: number, hotIndex: number): BoxLiveSample => ({
      ...sample(secondsAgo),
      gpus: [
        { index: 1 - hotIndex, load: 100, uuid: STEADY, encoder_load: 41, read_at: null },
        { index: hotIndex, load: 89, uuid: HOT, encoder_load: 0, read_at: null },
      ],
    });
    const cards: BoxLiveCard[] = [
      {
        key: 'hot',
        label: 'hot (bottom)',
        index: 0,
        uuid: HOT,
        read_at_ms: read,
        age_seconds: 12,
        stale: false,
      },
      {
        key: 'steady',
        label: 'steady (top)',
        index: 1,
        uuid: STEADY,
        read_at_ms: read,
        age_seconds: 12,
        stale: false,
      },
    ];
    // The cards trade indexes between the two samples: the hot line stays flat at 89 because it follows the UUID.
    const gpus = livePanels({ ...report([busy(2, 1), busy(0, 0)]), gpus: cards })[3];

    expect(gpus.figures).toBe('hot (bottom) 89 % · steady (top) 100 %');
    expect(gpus.lines.map((line) => line.name)).toEqual(['hot (bottom)', 'steady (top)']);
    expect(gpus.lines[0].path).toMatch(/^M [\d.]+ 9\.9 L 300\.0 9\.9$/);
    expect(gpus.asOf).toEqual({ words: `as of ${clockWords(read)}, 12 s ago`, stale: false });
  });

  it("says when the GPUs were read on the owner's clock, and stale past the server's line or with no time at all", () => {
    expect(clockWords(Date.parse('2026-12-10T17:09:33Z'))).toBe('11:09:33');
    const card = (age: number | null, stale: boolean): BoxLiveCard => ({
      key: 'hot',
      label: 'hot (bottom)',
      index: 1,
      uuid: 'GPU-462a8a8c-9f77-dc4c-de2b-e4f6f5b25b91',
      read_at_ms: age === null ? null : Date.parse('2026-12-10T17:09:33Z'),
      age_seconds: age,
      stale,
    });
    expect(gpuAsOf([card(12, false)])).toEqual({ words: 'as of 11:09:33, 12 s ago', stale: false });
    expect(gpuAsOf([card(180, true)])).toEqual({
      words: 'stale, as of 11:09:33, 180 s ago',
      stale: true,
    });
    expect(gpuAsOf([card(null, true)])?.stale).toBe(true);
    expect(gpuAsOf([card(null, true)])?.words).toMatch(/^stale/);
    expect(gpuAsOf([])).toBeUndefined();
    // Today's ring, from an agent that names no card: the panel reads stale, never a bare figure that passes for live.
    expect(livePanels(report([sample(0)]))[3].asOf?.stale).toBe(true);
  });

  it('puts now at the right edge and sixty seconds ago at the left, oldest first whatever the order sent', () => {
    const [cores] = livePanels(report([sample(0, 100), sample(60, 0)]));

    expect(cores.lines[0].path).toBe(
      `M 0.0 ${LIVE_BOX.height.toFixed(1)} L ${LIVE_BOX.width.toFixed(1)} 0.0`
    );
  });

  it('scales the network to the window peak and leaves the loopback out', () => {
    expect(networkTop([sample(0, 30, 3_000_000)])).toBe(4_194_304);
    expect(networkTop([])).toBe(1024);
    const network = livePanels(report([sample(0, 30, 3_000_000)]))[2];
    expect(network.top).toBe('4.0 MiB/s');
  });

  it('says rates and shares as System Monitor does, and draws nothing from an empty ring', () => {
    expect(rateWords(900)).toBe('900 B/s');
    expect(rateWords(17_300)).toBe('16.9 KiB/s');
    expect(shareOf(1, 3)).toBe(33.3);
    expect(shareOf(5, 0)).toBe(0);
    const empty = livePanels(report([], null));
    expect(empty.map((panel) => panel.figures)).toEqual(['', '', '', '']);
    expect(empty[0].lines).toEqual([]);
  });
});
