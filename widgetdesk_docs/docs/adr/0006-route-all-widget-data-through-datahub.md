# Route All Widget Data Through DataHub

Widgets read data through DataHub rather than collecting data directly. This lets the runtime merge duplicate subscriptions, centralize refresh policy, cache snapshots, enforce permissions, and express provider failures consistently.
