# Social media templates

Each template is an SVG you can open in Figma, Inkscape or a browser. The headline, subline and link are
plain `<text>` elements (ids `headline`, `subline`, `link`) set in Inter, so change them there; the logo and
the "by Helix Studios" line are outlined and should stay as they are. The PNG next to each SVG is the
ready-to-post export (`python3 tools/branding/build.py && node tools/branding/render.js branding/.render-jobs.json`).

| File | Size (px) | Use |
| --- | --- | --- |
| `instagram-post.svg` | 1080 x 1080 | Instagram feed post, square 1:1 (also LinkedIn and Facebook square posts) |
| `instagram-portrait.svg` | 1080 x 1350 | Instagram and Facebook feed post, portrait 4:5 |
| `instagram-story.svg` | 1080 x 1920 | Instagram and Facebook story or reel cover, 9:16 |
| `linkedin-post.svg` | 1200 x 627 | LinkedIn feed and link image, 1.91:1 |
| `linkedin-banner.svg` | 1584 x 396 | LinkedIn personal profile banner |
| `facebook-post.svg` | 1200 x 630 | Facebook feed and link image, 1.91:1 |
| `facebook-cover.svg` | 1702 x 630 | Facebook page cover (851x315 at 2x; phones crop the sides) |
| `github-social.svg` | 1280 x 640 | GitHub repository social preview (Settings > General > Social preview) |

Install Inter (https://rsms.me/inter, SIL Open Font License) before editing, or the text falls back to a system font.
