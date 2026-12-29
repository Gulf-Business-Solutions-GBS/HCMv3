import { DateTime } from 'luxon';

/**
 * Handed to a record's dialog when it is opened from an Employee Action (legacy "Action Data" buttons): a new
 * record is linked to the action and starts on the action's effective date.
 */
export interface EmployeeActionContext {
    employeeActionId: number;
    startDate: DateTime;
}
