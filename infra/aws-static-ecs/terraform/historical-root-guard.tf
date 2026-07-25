variable "allow_historical_root_operations" {
  description = "Emergency override for the retired root. Never enable it against an active production state key."
  type        = bool
  default     = false

  validation {
    condition     = var.allow_historical_root_operations
    error_message = "This Terraform root is retired. Use infra/environments/prod/foundation."
  }
}
