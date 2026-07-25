variable "resource_name_prefix" {
  description = "Stable prefix used in physical resource names."
  type        = string
}

variable "cloudfront_distribution_arn" {
  description = "Persistent CloudFront distribution authorized to invoke the Function URL."
  type        = string

  validation {
    condition     = trimspace(var.cloudfront_distribution_arn) != ""
    error_message = "cloudfront_distribution_arn is required for a private Lambda Function URL."
  }
}

variable "lambda_package_path" {
  description = "Path to an immutable Lambda ZIP package."
  type        = string

  validation {
    condition     = trimspace(var.lambda_package_path) != ""
    error_message = "lambda_package_path must identify the immutable deployment ZIP."
  }
}

variable "lambda_source_code_hash" {
  description = "Optional base64-encoded SHA-256 hash of the Lambda ZIP."
  type        = string
  default     = null
  nullable    = true
}

variable "function_name" {
  description = "Explicit Lambda function name. Leave empty to derive it from resource_name_prefix."
  type        = string
  default     = ""
}

variable "lambda_handler" {
  description = "Lambda .NET handler."
  type        = string
  default     = "Foton.Lambda::Foton.Lambda.Function::FunctionHandler"
}

variable "lambda_runtime" {
  description = "Lambda runtime identifier."
  type        = string
  default     = "dotnet10"
}

variable "architectures" {
  description = "Lambda instruction set architecture."
  type        = list(string)
  default     = ["x86_64"]
}

variable "memory_size" {
  description = "Lambda memory in MiB."
  type        = number
  default     = 512
}

variable "timeout_seconds" {
  description = "Lambda timeout in seconds."
  type        = number
  default     = 30
}

variable "reserved_concurrent_executions" {
  description = "Optional reserved concurrency. Null leaves it unreserved."
  type        = number
  default     = null
  nullable    = true
}

variable "quotes_bucket_name" {
  description = "Explicit quotes bucket name. Leave empty to generate one."
  type        = string
  default     = ""
}

variable "quotes_bucket_prefix" {
  description = "Quotes bucket prefix when no explicit name is supplied."
  type        = string
  default     = ""
}

variable "quotes_bucket_force_destroy" {
  description = "Delete all quote object versions during runtime destruction."
  type        = bool
  default     = true
}

variable "quotes_prefix" {
  description = "S3 key prefix used by the Lambda application."
  type        = string
  default     = "quotes/"
}

variable "allowed_origins" {
  description = "CORS origins accepted by the Function URL."
  type        = list(string)
}

variable "environment_variables" {
  description = "Additional Lambda environment variables."
  type        = map(string)
  default     = {}
}

variable "gmail_smtp_secret_name" {
  description = "Optional Secrets Manager secret name containing the Gmail SMTP credentials."
  type        = string
  default     = ""
}

variable "log_retention_days" {
  description = "CloudWatch log retention."
  type        = number
  default     = 14
}

variable "duration_alarm_threshold_ms" {
  description = "Duration threshold used by the Lambda alarm."
  type        = number
  default     = 5000
}

variable "alarm_actions" {
  description = "SNS or compatible ARNs notified by CloudWatch alarms."
  type        = list(string)
  default     = []
}

variable "tags" {
  description = "Additional tags for taggable resources."
  type        = map(string)
  default     = {}
}
