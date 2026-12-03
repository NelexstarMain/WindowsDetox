# Sessions hash images without limits, app rules hash within limits

`ProcessAdmission` offers two hashes on purpose. A session hashes the whole image with no size cap or timeout, because a large
allowlisted executable (a game, an IDE) must still be recognized, and an unrecognized image is blocked (fail closed). App rules
hash only local files outside the Windows directory, up to 512 MB and 2 s, because there a missed hash only means the rule does
not match, while a stalled hash would delay every reconcile pass.

## Considered Options
- One bounded hash for both: rejected, it would block allowlisted large programs during sessions.
