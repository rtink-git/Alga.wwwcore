# Third-party notices

Alga.wwwcore 7.1.0 includes NUglify 1.24.1, a fork of Microsoft Ajax Minifier.
The original license and copyright notices accompany the vendored files in
`ThirdParty/NUglify/LICENSE.txt`. The full Apache License 2.0 text is supplied
in `ThirdParty/NUglify/APACHE-2.0.txt`. These files are also included in the
NuGet distribution.

- NUglify: BSD-2-Clause (Alexandre Mutel and contributors).
- Microsoft Ajax Minifier portions: Apache-2.0 (Microsoft Corporation).
- Source provenance, archive digest and modifications:
  [UPSTREAM.md](ThirdParty/NUglify/UPSTREAM.md).

The Alga modifications to upstream source are mechanical: namespace isolation,
corresponding resource names, and nullable-context configuration. The original
parser algorithms are not modified. No upstream signing key or independently
licensed upstream test fixtures are distributed here.
