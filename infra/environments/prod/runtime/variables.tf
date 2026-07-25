variable "runtime_kind" {
  description = "Exclusive runtime architecture stored in the single runtime state."
  type        = string

  validation {
    condition     = contains(["ecs", "lambda"], var.runtime_kind)
    error_message = "runtime_kind must be ecs or lambda."
  }
}

variable "runtime_region" {
  description = "AWS region for the disposable runtime."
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
  description = "Stable physical name prefix."
  type        = string
  default     = "foton-ev-prod-us"
}

variable "allowed_origins" {
  description = "Public browser origins."
  type        = list(string)
  default = [
    "https://higgsenergia.com.br",
    "https://www.higgsenergia.com.br"
  ]
}

variable "additional_tags" {
  description = "Additional runtime tags."
  type        = map(string)
  default     = {}
}

# ECS inputs

variable "api_image" {
  description = "Immutable ECS image. Required when runtime_kind is ecs."
  type        = string
  default     = ""
}

variable "api_cpu" {
  description = "ECS task CPU units."
  type        = number
  default     = 256
}

variable "api_memory" {
  description = "ECS task memory in MiB."
  type        = number
  default     = 512
}

variable "api_desired_count" {
  description = "Initial ECS task count."
  type        = number
  default     = 1
}

variable "vpc_cidr" {
  description = "Disposable ECS VPC CIDR."
  type        = string
  default     = "10.61.0.0/16"
}

variable "alb_ingress_cidrs" {
  description = "Optional operator CIDRs for direct ALB validation before CloudFront activation."
  type        = list(string)
  default     = []
}

variable "snapshot_bucket_name" {
  description = "Explicit ECS snapshot bucket name."
  type        = string
  default     = ""
}

variable "snapshot_bucket_prefix" {
  description = "ECS snapshot bucket prefix."
  type        = string
  default     = ""
}

variable "snapshot_bucket_force_destroy" {
  description = "Delete snapshot versions during ECS destroy."
  type        = bool
  default     = true
}

variable "sqlite_object_key" {
  description = "SQLite snapshot object key."
  type        = string
  default     = "sqlite/foton.db"
}

variable "schedule_enabled" {
  description = "Create ECS scheduled scaling."
  type        = bool
  default     = false
}

variable "schedule_timezone" {
  description = "ECS schedule timezone."
  type        = string
  default     = "America/Sao_Paulo"
}

variable "api_start_schedule" {
  description = "ECS start schedule."
  type        = string
  default     = "cron(0 8 * * ? *)"
}

variable "api_stop_schedule" {
  description = "ECS stop schedule."
  type        = string
  default     = "cron(0 0 * * ? *)"
}

# Lambda inputs

variable "cloudfront_distribution_arn" {
  description = "Foundation distribution ARN. Required when runtime_kind is lambda."
  type        = string
  default     = ""
}

variable "lambda_package_path" {
  description = "Immutable Lambda ZIP path. Required when runtime_kind is lambda."
  type        = string
  default     = ""
}

variable "lambda_source_code_hash" {
  description = "Optional base64-encoded SHA-256 of the Lambda ZIP."
  type        = string
  default     = null
  nullable    = true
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

variable "lambda_architectures" {
  description = "Lambda architectures."
  type        = list(string)
  default     = ["x86_64"]
}

variable "lambda_memory_size" {
  description = "Lambda memory in MiB."
  type        = number
  default     = 512
}

variable "lambda_timeout_seconds" {
  description = "Lambda timeout in seconds."
  type        = number
  default     = 30
}

variable "quotes_bucket_name" {
  description = "Explicit quotes bucket name."
  type        = string
  default     = ""
}

variable "quotes_bucket_prefix" {
  description = "Quotes bucket prefix."
  type        = string
  default     = ""
}

variable "quotes_bucket_force_destroy" {
  description = "Delete quote object versions during Lambda destroy."
  type        = bool
  default     = true
}

variable "quotes_prefix" {
  description = "Quote object key prefix."
  type        = string
  default     = "quotes/"
}

variable "lambda_environment_variables" {
  description = "Additional Lambda environment variables."
  type        = map(string)
  default     = {}
}

variable "gmail_smtp_secret_name" {
  description = "Secrets Manager secret name containing the Gmail SMTP credentials."
  type        = string
  default     = ""
}

variable "lambda_duration_alarm_threshold_ms" {
  description = "Lambda duration alarm threshold."
  type        = number
  default     = 5000
}

variable "alarm_actions" {
  description = "Alarm notification ARNs."
  type        = list(string)
  default     = []
}
