# Separate DataHub From ActionService

DataHub handles read data and ActionService handles side effects. Keeping `launcher.apps` separate from `launcher.open`, for example, gives read and write operations different permission checks, error handling, and lifecycle rules.
