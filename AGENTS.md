Work on automation/sprint. Fetch main and the development branch before starting.
Read PROGRESS.md and select the first unfinished acceptance criterion. Keep changes within
one milestone. Use synthetic fixtures and describe work in original engineering language.
Keep reference documents, credentials and local configuration outside version control.

Run each of the four checks in README.md and exercise the changed route or workflow.
Record the command, observed result and any blocked dependency in PROGRESS.md.
A failed or unexecuted check stays open. Commit verified changes with the current
timestamp. If the four gates pass, push normally and reuse the open draft PR from
automation/sprint to main, or create one if absent. Include test evidence and any
remaining integration gaps. Stop on divergent remote history. Leave merging and
schedule activation to the owner.
