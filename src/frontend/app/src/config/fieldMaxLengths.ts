/**
 * Client-side caps aligned with Violet.Domain.Common.FieldMaxLengths and agent field_max_lengths.
 * Keep numeric values in sync when backend limits change.
 */
export const FIELD_MAX_LENGTH = {
  todoTitle: 200,
  todoDescription: 4000,
  todoListName: 200,
  todoListDescription: 2000,
  goalTitle: 200,
  goalDescription: 4000,
  displayName: 200,
  /** User message in chat composer; matches PostMessageBody.max_length (agent). */
  chatComposer: 8000,
  /** SMS / verification address before channel binding row (VerificationCode.Address). */
  verificationAddress: 256,
  smsVerificationCode: 6,
} as const
