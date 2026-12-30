/**
 * Does:      Draws one post in full, in the feed layout readers know from LinkedIn and in the site's own colours: who wrote
 *            it (his photo in the gold ring), when and how long it takes, the title as a link (left to the page's own
 *            h1 when the post is open on its own address) to the post's own address (a plain click opens it in place
 *            where the page says how, a modified click keeps the browser's meaning), where a search matched, "From the work" when a review route case
 *            card names the post, its topics and keywords, the body drawn
 *            on save on a soft white backing and clamped with "see more", the slides (PostSlides; from 1280, a post open in
 *            full keeps its text to a reading column and sets its slides beside it), the
 *            reads and the week's reads each from 100 up (no row under that), and three actions (comment on LinkedIn, read the code, copy the link). Reports the read and what the
 *            reader does, a link in the body as a click that names its host.
 * Does not:  Fetch the post (BlogPage hands it over), draw the body's Markdown (the API drew it on save) or keep anything
 *            about the reader (useBlogReport.ts sends, the API keeps).
 * Used by:   BlogPage.tsx.
 */
import { useCallback, useEffect, useRef, useState } from 'react';
import { markLinkRows, postDate, READS_SHOWN_FROM, type BlogPost } from '../../../lib/blog';
import { matchLine, minutesLine, type FilterLabels } from '../../../lib/blogFilter';
import { useBlogReport } from '../../../hooks/useBlogReport';
import { fromTheWork } from '../../../lib/reviewCases';
import { AUTHOR_PHOTO } from '../../../lib/authorCard';
import { BlogTags, Marked } from '../BlogTags';
import { PostSlides } from '../PostSlides';
import { PostTitleLink } from '../PostTitleLink';
import { SlideViewer } from '../SlideViewer';
import styles from './BlogPostCard.module.css';

/** The author's line, the resume's own words. */
const AUTHOR = {
  name: 'Steven Stout',
  headline:
    'Staff .NET Engineer | AI-Assisted Development with Quality Gates | 12 Years Full Stack .NET, 7 Fully Remote',
};

/** The address a copied link carries: the post on the blog, with no tagged code, and a slide when one is named. */
export function postAddress(slug: string, slide?: number): string {
  const origin = typeof window === 'undefined' ? '' : window.location.origin;
  return `${origin}/blog/${slug}${slide ? `?slide=${slide}` : ''}`;
}

export function BlogPostCard({
  post,
  open = false,
  matched = [],
  terms = [],
  labels = null,
  slide = null,
  onSlide = () => {},
  onTopic = () => {},
  onKeyword = () => {},
  onOpen,
}: {
  post: BlogPost;
  open?: boolean;
  matched?: string[];
  terms?: readonly string[];
  labels?: FilterLabels | null;
  slide?: number | null;
  onSlide?: (position: number | null) => void;
  onTopic?: (key: string) => void;
  onKeyword?: (key: string) => void;
  /** Opens the post at its own address in place; without it, a plain click on the title on the list loads the address. */
  onOpen?: (slug: string) => void;
}) {
  const card = useRef<HTMLElement>(null);
  const send = useBlogReport(post.slug, card);
  const [unclamped, setUnclamped] = useState(open);
  const [copied, setCopied] = useState(false);
  const viewing = slide === null ? -1 : post.images.findIndex((image) => image.position === slide);
  const line = matchLine(matched);
  // A post a case card names leads back to that card (reviewCases.ts); none does yet, so nothing is drawn today.
  const work = fromTheWork(post.slug, '');

  // From 1280 a post drawn in full keeps its text to a reading column and sets its slides beside it.
  const beside = unclamped && post.images.length > 0;

  // #region slides-seen
  // Each slide counts once, when most of it has been in the strip's view (PostSlides), or when the viewer shows it.
  const seen = useCallback((position: string) => send('slide', position), [send]);
  useEffect(() => {
    if (viewing >= 0) send('slide', String(post.images[viewing].position));
  }, [send, viewing, post.images]);
  // #endregion slides-seen

  const openSlides = (position: number) => {
    send('click', 'slides');
    onSlide(position);
  };

  const copy = () => {
    send('copy', '1');
    void navigator.clipboard
      ?.writeText(postAddress(post.slug))
      .then(() => setCopied(true))
      .catch(() => {});
  };

  return (
    <article
      ref={card}
      className={`${styles.card} op-glass op-tile`}
      aria-labelledby={open ? 'blog-title' : `post-${post.slug}`}
      data-testid="blog-post"
    >
      <header className={styles.who}>
        <img
          className={styles.avatar}
          src={AUTHOR_PHOTO}
          width={56}
          height={56}
          alt=""
          data-mock="byline-photo"
        />
        <div>
          <p className={styles.name}>{AUTHOR.name}</p>
          <p className={styles.headline}>{AUTHOR.headline}</p>
          <p className={styles.when}>
            <time dateTime={post.published_at}>{postDate(post.published_at)}</time> · first posted
            on LinkedIn · {minutesLine(post.reading_minutes)}
          </p>
        </div>
      </header>

      {/* On its own page the post's title is the page's h1, so the card does not print it again. */}
      {!open && (
        <h2 id={`post-${post.slug}`} className={styles.title}>
          <PostTitleLink slug={post.slug} onOpen={onOpen} here={open}>
            <Marked text={post.title} terms={terms} />
          </PostTitleLink>
        </h2>
      )}
      {line && (
        <p className={styles.why} data-testid="blog-matched">
          {line}
        </p>
      )}
      {work && (
        <p className={styles.why} data-testid="blog-from-work">
          <a href={work.href}>{work.line}</a>
        </p>
      )}
      <BlogTags
        topics={post.topics}
        keywords={post.keywords}
        labels={labels}
        onTopic={onTopic}
        onKeyword={onKeyword}
      />

      <div
        className={beside ? `${styles.read} ${styles.beside}` : styles.read}
        data-mock="post-read"
      >
        <div className={styles.text} data-mock="post-text">
          {/* The body was drawn to HTML on save from the post's own Markdown, every piece of its text escaped and only an
              http or https address let through as a link (BlogBodyHtml); a click on a link is a way out of the post. */}
          <div
            className={unclamped ? styles.body : `${styles.body} ${styles.clamped}`}
            data-testid="blog-post-body"
            onClick={(event) => {
              const link = (event.target as HTMLElement).closest('a');
              if (!link) return;
              try {
                send('click', `body:${new URL(link.href).host}`);
              } catch {
                // Not an address the browser can read: the link still opens, and nothing is kept about it.
              }
            }}
            dangerouslySetInnerHTML={{ __html: markLinkRows(post.body_html) }}
          />
          {!unclamped && (
            <button
              type="button"
              className={styles.more}
              onClick={() => {
                setUnclamped(true);
                send('more', '1');
              }}
            >
              …see more
            </button>
          )}
        </div>
        {post.images.length > 0 && (
          <PostSlides images={post.images} beside={beside} onOpen={openSlides} onSeen={seen} />
        )}
      </div>

      {/* A small count reads as nobody came, so each is drawn from READS_SHOWN_FROM up, and the row only with one. */}
      {(post.reads >= READS_SHOWN_FROM || post.reads7d >= READS_SHOWN_FROM) && (
        <p className={styles.stats} data-testid="blog-post-reads">
          {post.reads >= READS_SHOWN_FROM && (
            <span>
              <strong>{post.reads}</strong> reads on TheYard
            </span>
          )}
          {post.reads7d >= READS_SHOWN_FROM && <span>{post.reads7d} this week</span>}
        </p>
      )}

      <div className={styles.actions}>
        <a
          href={post.linkedin_url}
          target="_blank"
          rel="noreferrer"
          onClick={() => send('click', 'linkedin')}
        >
          Comment on LinkedIn
        </a>
        {post.code_url !== null && (
          <a
            href={post.code_url}
            target="_blank"
            rel="noreferrer"
            onClick={() => send('click', 'code')}
          >
            Read the code
          </a>
        )}
        <button type="button" onClick={copy}>
          {copied ? 'Link copied' : 'Copy link'}
        </button>
      </div>

      {viewing >= 0 && (
        <SlideViewer
          title={post.title}
          images={post.images}
          at={viewing}
          slideAddress={(position) => postAddress(post.slug, position)}
          onMove={(index) => onSlide(post.images[index].position)}
          onClose={() => onSlide(null)}
        />
      )}
    </article>
  );
}
