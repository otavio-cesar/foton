variable "foundation_region" {
  description = "Region of the persistent frontend bucket."
  type        = string
  default     = "us-east-1"
}

variable "project_name" {
  description = "Project tag."
  type        = string
  default     = "foton-ev"
}

variable "environment" {
  description = "Environment tag."
  type        = string
  default     = "prod"
}

variable "resource_name_prefix" {
  description = "Stable physical name prefix. Preserve the current value during state migration."
  type        = string
  default     = "foton-ev-prod-us"
}

variable "frontend_bucket_name" {
  description = "Existing or explicit frontend bucket name. Leave empty only for a new foundation."
  type        = string
  default     = ""
}

variable "frontend_bucket_prefix" {
  description = "Frontend bucket prefix when no explicit name is supplied."
  type        = string
  default     = ""
}

variable "frontend_origin_id" {
  description = "Stable CloudFront frontend origin ID."
  type        = string
  default     = "frontend-s3-us"
}

variable "api_origin_id" {
  description = "Stable CloudFront API origin ID."
  type        = string
  default     = "api-runtime"
}

variable "api_mode" {
  description = "active sends API requests to api_origin; maintenance returns 503 at the edge."
  type        = string
  default     = "maintenance"

  validation {
    condition     = contains(["active", "maintenance"], var.api_mode)
    error_message = "api_mode must be active or maintenance."
  }
}

variable "api_origin" {
  description = "Origin contract copied from the runtime output. It may be null in maintenance mode."
  type = object({
    kind        = string
    domain_name = string
  })
  default  = null
  nullable = true
}

variable "allowed_origins" {
  description = "Public browser origins."
  type        = list(string)
  default = [
    "https://higgsenergia.com.br",
    "https://www.higgsenergia.com.br"
  ]
}

variable "custom_domain_names" {
  description = "CloudFront aliases; the first item is the hosted zone name."
  type        = list(string)
  default = [
    "higgsenergia.com.br",
    "www.higgsenergia.com.br"
  ]
}

variable "enable_custom_domain" {
  description = "Attach the ACM certificate and aliases."
  type        = bool
  default     = false
}

variable "manage_route53_zone" {
  description = "Create and manage the Route 53 hosted zone."
  type        = bool
  default     = true
}

variable "existing_route53_zone_id" {
  description = "Existing Route 53 zone ID when manage_route53_zone is false."
  type        = string
  default     = ""
}

variable "price_class" {
  description = "CloudFront price class."
  type        = string
  default     = "PriceClass_100"
}

variable "additional_tags" {
  description = "Additional foundation tags."
  type        = map(string)
  default     = {}
}
