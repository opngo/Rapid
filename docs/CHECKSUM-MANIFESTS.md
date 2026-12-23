# Experimental checksum manifest import

For a completed non-torrent file, open **Details → Integrity → Import checksum list (experimental)**. Select a local UTF-8 text manifest; rapid matches the file’s actual on-disk basename case-insensitively and fills the digest/algorithm. Nothing is hashed automatically. Then explicitly choose **Calculate / verify**. Cancel and leaving the page stop outstanding import work.

Supported entries:
- GNU text: `<hex digest>  <filename>` (two spaces).
- GNU binary: `<hex digest> *<filename>`.
- BSD: `SHA256 (<filename>) = <hex digest>`; SHA512, SHA1 and MD5 labels are also recognized, including SHA-256/SHA-512/SHA-1 spelling.
- Blank lines and lines starting with `#` are ignored; a UTF-8 BOM is accepted.

Limits: 2 MiB, 10,000 entries, 2048 characters per line, 240-character plain basenames. No directories, traversal, rooted/drive paths, alternate streams, reserved Windows names, duplicate/case-colliding names, GNU escaped records, PGP wrappers or unsupported lines. An unsupported entry rejects the list conservatively, even if another entry would match. Import never opens filenames from the manifest; only the selected manifest is read. If rapid renamed the download after a collision, a publisher list using the original name will not match: use manual digest entry after checking the source.

A digest match is not publisher identity, signature verification or malware scanning. MD5/SHA-1 are legacy corruption checks. Trust the publisher independently. Expected digests are session UI state, not persisted; automatic verify-after-completion and signed-list workflows remain future work.

Portable tests cover formats, exact matching, duplicate/path rejection, label/length disagreement, budgets, UTF-8/BOM, no reads of named payloads and cancellation. Native Windows picker/keyboard/close-during-import acceptance is pending.
