/** 生成文件 --> pnpm run generate:employee-api <Springdoc JSON>。手动改动请提交到对应 Java 接口模型。 */

interface EmployeeSchemas {
  "EmployeeAccountCreated": { "avatarUrl": string | null; "delivery": string; "departmentName": string; "displayName": string; "expiresAt": string; "gender": string; "hasAvatar": boolean; "id": string; "isAdmin": boolean; "isInitialAdmin": boolean; "orgId": string; "phone": string | null; "positionIds": Array<string>; "positions": Array<EmployeeSchemas["PositionOption"]>; "status": string; "temporaryPassword": string | null; "username": string }
  "EmployeeAccountDetail": { "avatarUrl": string | null; "canChangeAdministrator": boolean; "canEdit": boolean; "canResetCredential": boolean; "createdAt": string; "createdById": string | null; "createdByType": string; "departmentName": string; "displayName": string; "email": string | null; "emailVerified": boolean; "gender": string; "hasAvatar": boolean; "id": string; "isAdmin": boolean; "isInitialAdmin": boolean; "orgId": string; "phone": string | null; "positionIds": Array<string>; "positions": Array<EmployeeSchemas["PositionOption"]>; "roles": Array<EmployeeSchemas["EmployeeAccountRole"]>; "status": string; "updatedAt": string; "updatedById": string | null; "updatedByType": string; "username": string }
  "EmployeeAccountListItem": { "avatarUrl": string | null; "canChangeAdministrator": boolean; "canChangeStatus": boolean; "canEdit": boolean; "canResetCredential": boolean; "departmentName": string; "displayName": string; "gender": string; "hasAvatar": boolean; "id": string; "isAdmin": boolean; "isInitialAdmin": boolean; "orgId": string; "phone": string | null; "positionIds": Array<string>; "positions": Array<EmployeeSchemas["PositionOption"]>; "status": string; "username": string }
  "EmployeeAccountPage": { "items": Array<EmployeeSchemas["EmployeeAccountListItem"]>; "page": number; "pageSize": number; "total": number }
  "EmployeeAccountRole": { "id": string; "name": string }
  "EmployeeAccountSummary": { "avatarUrl": string | null; "departmentName": string; "displayName": string; "gender": string; "hasAvatar": boolean; "id": string; "isAdmin": boolean; "isInitialAdmin": boolean; "orgId": string; "phone": string | null; "positionIds": Array<string>; "positions": Array<EmployeeSchemas["PositionOption"]>; "status": string; "username": string }
  "EmployeeActiveSession": { "id": string; "issuedAt": string; "lastSeenAt": string; "sourceIp": string; "userAgent": string }
  "EmployeeApiError": { "code": string; "details"?: { [key: string]: unknown }; "message": string; "requestId": string }
  "EmployeeAssignmentInput": { "isAdmin": boolean; "roleIds": Array<string> }
  "EmployeeAssignments": { "id": string; "isAdmin": boolean; "roleIds": Array<string> }
  "EmployeeBatchTransferResult": { "skippedCount": number; "updatedCount": number }
  "EmployeeCreateInput": { "departmentId": string; "displayName": string; "email"?: string; "gender"?: string; "phone"?: string | null; "positionIds"?: Array<string>; "username": string }
  "EmployeeCredential": { "delivery": string; "expiresAt": string; "temporaryPassword": string | null; "username": string }
  "EmployeeEditInput": { "departmentId"?: string; "displayName"?: string; "gender"?: string; "phone"?: string | null; "positionIds"?: Array<string> }
  "EmployeeStatusInput": { "status": string }
  "EmployeeTransferInput": { "departmentId": string; "userIds": Array<string> }
  "EmployeeUnlockInput": { "reason": string }
  "PositionOption": { "code": string; "id": string; "name": string }
}

export interface EmployeeOperations {
  employeeAccountList: { response: EmployeeSchemas["EmployeeAccountPage"]; query: { "departmentId"?: string; "keyword"?: string; "page"?: number; "pageSize"?: number; "positionId"?: string; "status"?: string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountGet: { response: EmployeeSchemas["EmployeeAccountDetail"]; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountCreate: { response: EmployeeSchemas["EmployeeAccountCreated"]; body: EmployeeSchemas["EmployeeCreateInput"]; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountEdit: { response: EmployeeSchemas["EmployeeAccountSummary"]; body: EmployeeSchemas["EmployeeEditInput"]; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountStatus: { response: EmployeeSchemas["EmployeeAccountSummary"]; body: EmployeeSchemas["EmployeeStatusInput"]; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountReset: { response: EmployeeSchemas["EmployeeCredential"]; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountAssign: { response: EmployeeSchemas["EmployeeAssignments"]; body: EmployeeSchemas["EmployeeAssignmentInput"]; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountTransfer: { response: EmployeeSchemas["EmployeeBatchTransferResult"]; body: EmployeeSchemas["EmployeeTransferInput"]; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountUnlock: { response: void; body: EmployeeSchemas["EmployeeUnlockInput"]; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountSessions: { response: Array<EmployeeSchemas["EmployeeActiveSession"]>; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountRevokeAll: { response: void; path: { "id": string }; error: EmployeeSchemas["EmployeeApiError"] }
  employeeAccountRevoke: { response: void; path: { "id": string; "session": string }; error: EmployeeSchemas["EmployeeApiError"] }
}
