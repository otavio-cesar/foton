variable "resource_name_prefix" {
  description = "Stable prefix used when Terraform generates the frontend bucket name."
  type        = string
}

variable "bucket_name" {
  description = "Existing or explicit frontend bucket name. Leave empty to use bucket_prefix."
  type        = string
  default     = ""
}

variable "bucket_prefix" {
  description = "Prefix used when bucket_name is empty."
  type        = string
  default     = ""
}

variable "force_destroy" {
  description = "Delete objects when destroying the bucket. Keep false for the persistent frontend."
  type        = bool
  default     = false
}

variable "versioning_enabled" {
  description = "Enable S3 object versioning."
  type        = bool
  default     = true
}

variable "tags" {
  description = "Additional tags for module resources."
  type        = map(string)
  default     = {}
}
