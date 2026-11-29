import { describe, expect, it } from 'vitest';
import { AUTHOR_PHOTO } from './authorCard';
import { HELLO, HELLO_PHOTO } from './hello';

describe('the hello on the home page head (profileaudit1127, H2)', () => {
  // That About's document says the same two, word for word, is held in render/about.test.ts: the image's build copies
  // no docs/ into src, so a test under src may not read it (DockerBuildInputsTests).
  it('greets and says what he builds in the words About opens with', () => {
    expect(HELLO.greeting).toBe("Hi, I'm Steve.");
    expect(HELLO.line).toBe(
      'I build the systems that make delivery boring in the best way, then coach people inside them.'
    );
  });

  it('draws the badge photo the blog and the Start here door draw, in its two cuts', () => {
    expect(HELLO_PHOTO.src).toBe(AUTHOR_PHOTO);
    expect(HELLO_PHOTO.srcSet).toContain('steve-176.webp 176w');
    expect(HELLO_PHOTO.srcSet).toContain('steve-264.webp 264w');
    expect(HELLO_PHOTO.alt).toBe('Steven Stout');
  });
});
