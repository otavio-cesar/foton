variable "runtime_region" {
  description = "AWS region of the ECS runtime."
  type        = string
}

variable "resource_name_prefix" {
  description = "Stable prefix used in physical resource names."
  type        = string
}

variable "api_image" {
  description = "Immutable container image for the API."
  type        = string

  validation {
    condition     = trimspace(var.api_image) != "" && !endswith(var.api_image, ":latest")
    error_message = "api_image must use a non-empty immutable tag instead of latest."
  }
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
  description = "Initial ECS service task count."
  type        = number
  default     = 1

  validation {
    condition     = contains([0, 1], var.api_desired_count)
    error_message = "The SQLite runtime supports only zero or one ECS task."
  }
}

variable "api_container_port" {
  description = "Container port exposed by the API."
  type        = number
  default     = 8080
}

variable "api_health_check_path" {
  description = "ALB target group health check path."
  type        = string
  default     = "/health"
}

variable "capacity_provider" {
  description = "ECS capacity provider."
  type        = string
  default     = "FARGATE_SPOT"
}

variable "allowed_origins" {
  description = "CORS origins passed to the API."
  type        = list(string)
}

variable "vpc_cidr" {
  description = "CIDR block for the disposable ECS VPC."
  type        = string
  default     = "10.61.0.0/16"
}

variable "availability_zone_count" {
  description = "Number of public availability zones used by the ALB and ECS."
  type        = number
  default     = 2

  validation {
    condition     = var.availability_zone_count >= 2
    error_message = "At least two availability zones are required by the ALB."
  }
}

variable "alb_ingress_cidrs" {
  description = "Additional CIDR ranges allowed to reach the ALB for controlled pre-activation validation."
  type        = list(string)
  default     = []
}

variable "snapshot_bucket_name" {
  description = "Explicit SQLite snapshot bucket name. Leave empty to generate one."
  type        = string
  default     = ""
}

variable "snapshot_bucket_prefix" {
  description = "SQLite snapshot bucket prefix when no explicit name is supplied."
  type        = string
  default     = ""
}

variable "snapshot_bucket_force_destroy" {
  description = "Delete all snapshot object versions during runtime destruction."
  type        = bool
  default     = true
}

variable "sqlite_object_key" {
  description = "S3 key used for the SQLite snapshot."
  type        = string
  default     = "sqlite/foton.db"
}

variable "log_retention_days" {
  description = "CloudWatch log retention."
  type        = number
  default     = 14
}

variable "schedule_enabled" {
  description = "Create scheduled ECS scaling."
  type        = bool
  default     = false
}

variable "schedule_timezone" {
  description = "Timezone used by scheduled scaling."
  type        = string
  default     = "America/Sao_Paulo"
}

variable "api_start_schedule" {
  description = "Schedule that starts the ECS service."
  type        = string
  default     = "cron(0 8 * * ? *)"
}

variable "api_stop_schedule" {
  description = "Schedule that stops the ECS service."
  type        = string
  default     = "cron(0 0 * * ? *)"
}

variable "tags" {
  description = "Additional tags for taggable resources."
  type        = map(string)
  default     = {}
}
