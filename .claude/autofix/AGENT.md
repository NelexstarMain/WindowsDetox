# Autofix agent lessons

Process rules learned from verifier verdicts. Appended by `eng/autofix/autofix.py apply-lessons`; humans may edit or prune.

- Run the portable tests at the reproduce commit before writing the fix; a test that already passes reproduces nothing. (seed)
- For WindowsOnly WPF tests, load the app's merged resource dictionaries in the test Application before measuring layout, so the red run fails on the symptom and not on a missing resource. (#11)
