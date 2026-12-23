# rapid feature website

Static HTML, CSS and JavaScript in `website/`; no Node build or external libraries.

The page is an editorial list of source-implemented features, not a working product demo. No generated telemetry, speed claims, fake progress or mock application controls. Experimental and planned capabilities are explicitly bounded. Decorative ASCII water and title/scroll animation do not represent transfer data.

Layouts include sticky transfer headings, staggered browser/media features, a workspace ledger, expandable native details, tools and source-build instructions. Word-preserving per-letter titles retain accessible labels. Reduced motion disables reveals, cursor blur and drift; no-JavaScript content remains readable.

Serve with `python3 -m http.server 8085 --bind 0.0.0.0 --directory website`.
Validate with `python3 tools/validate-website.py`; add `--url http://127.0.0.1:8085/` for Playwright browser checks. Set `RAPID_CHROMIUM_EXECUTABLE` if needed. Tests cover eight widths from 320–1920px and real roadmap filters,, overflow, keyboard details, chapter tracking, cursor lens, reduced motion and WebGL context recovery.

The roadmap section lists four source-implemented experiments and five planned directions. Filter controls hide/show real descriptions and retain native keyboard interaction. Planned work must never be presented as available. Mobile chapter links wrap; detail/filter targets are at least 44px tall.


## 1.6.9 tray update

The 1.6.9 feature ledger now describes the WinUI 3 Acrylic tray menu, fitted Fluent icons, checked speed/background choices and material/accessibility fallbacks. Source-only/Windows-validation limitations remain explicit.


## Headless CLI and static-site mirror — 1.6.9

The real-feature page now describes the headless CLI, same-engine transfers, ASCII ghost/progress interface, read-only shared app jobs and bounded public static-site mirror. It links to the actual clisyntax.md source reference. No terminal mockup, fake live transfer or “GUI-free means faster network” claim is added.

Validation for the CLI article: static syntax/assets checks plus eight-width DOM overflow and keyboard disclosure/reference-link checks pass with the decorative shader disabled. The full SwiftShader/lens matrix timed out here; that run is not counted as passed.
