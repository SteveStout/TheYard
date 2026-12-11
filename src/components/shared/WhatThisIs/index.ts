/**
 * Does:      The folder entry for WhatThisIs: re-exports WhatThisIs, so an import names the folder, components/shared/WhatThisIs.
 * Does not:  Hold code of its own: everything it gives is the folder's.
 * Used by:   LandingHead.tsx, ReviewVerdict.tsx.
 */
export { WhatThisIs } from './WhatThisIs';
