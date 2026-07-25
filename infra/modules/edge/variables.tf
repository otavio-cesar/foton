variable "resource_name_prefix" {
  description = "Stable prefix used in physical resource names."
  type        = string
}

variable "frontend_bucket_domain_name" {
  description = "Regional S3 domain for the private frontend origin."
  type        = string
}

variable "frontend_origin_id" {
  description = "Stable CloudFront origin ID for the frontend."
  type        = string
  default     = "frontend-s3"
}

variable "api_origin_id" {
  description = "Stable CloudFront origin ID reused by either runtime kind."
  type        = string
  default     = "api-runtime"
}

variable "api_mode" {
  description = "Whether API requests reach the runtime or receive a maintenance response."
  type        = string
  default     = "maintenance"

  validation {
    condition     = contains(["active", "maintenance"], var.api_mode)
    error_message = "api_mode must be active or maintenance."
  }
}

variable "api_origin" {
  description = "Origin contract exported by the active runtime. It may be null only in maintenance mode."
  type = object({
    kind        = string
    domain_name = string
  })
  default  = null
  nullable = true

  validation {
    condition = (
      var.api_origin == null ||
      (
        contains(["alb", "lambda"], var.api_origin.kind) &&
        trimspace(var.api_origin.domain_name) != ""
      )
    )
    error_message = "api_origin.kind must be alb or lambda and domain_name must not be empty."
  }
}

variable "allowed_origins" {
  description = "CORS origins included in maintenance responses and forwarded to the runtime."
  type        = list(string)
  default     = []
}

variable "maintenance_retry_after_seconds" {
  description = "Retry-After value returned by the maintenance function."
  type        = number
  default     = 300
}

variable "custom_domain_names" {
  description = "CloudFront aliases. The first item is the Route 53 zone name."
  type        = list(string)
  default     = []
}

variable "enable_custom_domain" {
  description = "Attach the ACM certificate and aliases to CloudFront."
  type        = bool
  default     = false
}

variable "manage_route53_zone" {
  description = "Create and manage the Route 53 hosted zone."
  type        = bool
  default     = true
}

variable "existing_route53_zone_id" {
  description = "Existing hosted zone ID when manage_route53_zone is false."
  type        = string
  default     = ""
}

variable "price_class" {
  description = "CloudFront price class."
  type        = string
  default     = "PriceClass_100"
}

variable "tags" {
  description = "Additional tags for taggable resources."
  type        = map(string)
  default     = {}
}
