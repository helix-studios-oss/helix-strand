# The Guide

The pages of the Guide are the `strand-guide.json` (English) and `strand-guide.es.json` (Spanish) of each package:
`engines/unity/com.helixstudios.strand/Modules/*/` and `modules/*/unity/`. Edit them by hand, both languages at once, then run:

```
python3 tools/guide/check.py          # every node has its page, and every link, lesson and demo exists
python3 tools/schema-check/check.py   # their schema
python3 tools/guide/demos.py          # writes Documentation~/demos.md and demos.es.md again
```

A new demo needs a lesson that tours it (`tour-<demo id>`) and a `demo:<demo id>` in the `related` of the pages it shows.

Text is original. Do not paste documentation of other products.
