# MON-09 | Forecast capacity and flag anomalies

M4 · offline · Prerequisite MON-08

## Implement

Use retained complete volume/log/tempdb series in `src/Advisor.Core/Monitoring/Trends` and capacity read models and panels. Report time-band baseline, coverage, uncertainty, as-of time and horizon; reset continuity on resize/epoch change and abstain for insufficient evidence. No autonomous forecasting action or savings claims.

## Verify

Use chronological holdouts, sparse and seasonal counterexamples, resize/reset, flat slope, DST and known trend. Report forecast error and false-alert rate on labeled data, with reproducible fixtures and browser tests for insufficient histories.
