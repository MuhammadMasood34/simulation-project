# Coding Practices for the Queueing Project

- Keep queue formulas, sampling, and scheduling in `queue-core.js`. Keep DOM access and formatting in the page scripts.
- Give every input a label and state whether it represents a rate, a time, or a count. Parse the full value and validate it before generating data or displaying results.
- Keep times unrounded in calculations. Round for display only. Use the same simulation horizon for all server-utilization figures.
- Share logic between models when their behavior matches. Preserve the differences in distributions, server counts, and exact versus approximate formulas.
- Bound loops that depend on probabilities or user input. Show a helpful error for invalid or out-of-range values, and clear stale results before showing it.
- Use descriptive names, simple control flow, and `textContent` for user-facing values. Document any formula or sampling step whose purpose is hard to infer from the code.
- Check behavior through the normal page controls. Verify a hand-worked schedule with idle time, a known steady-state result, and at least one invalid input.
- For sampling changes, use a repeatable random stream during checks and compare sample moments with the distribution’s expected moments.
- Update the README when inputs, assumptions, limits, or output definitions change.
