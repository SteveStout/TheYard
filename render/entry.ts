/**
 * Does:      Is the one module the rendering service's build starts from: the renderer, the page reader the readiness
 *            probe uses, and the robots header a site's path earns.
 * Does not:  Listen for requests (server.mjs does) or hold any rule of its own.
 * Used by:   the build in render/vite.config.ts, whose output server.mjs imports.
 */
export { createRenderer, RENDERED_HEADER, type OwnBuild, type Render } from './render';
export { servedPages } from './page';
export { pagePath, robotsFor } from './pageAnswer';
