locals {
  tags = merge(var.additional_tags, {
    Project     = var.project_name
    Environment = var.environment
    ManagedBy   = "terraform"
    Stack       = "runtime-${var.runtime_kind}"
  })
}

module "ecs" {
  for_each = var.runtime_kind == "ecs" ? { active = true } : {}
  source   = "../../../modules/backend-ecs"

  providers = {
    aws             = aws
    aws.autoscaling = aws.autoscaling
  }

  runtime_region                = var.runtime_region
  resource_name_prefix          = var.resource_name_prefix
  api_image                     = var.api_image
  api_cpu                       = var.api_cpu
  api_memory                    = var.api_memory
  api_desired_count             = var.api_desired_count
  allowed_origins               = var.allowed_origins
  vpc_cidr                      = var.vpc_cidr
  alb_ingress_cidrs             = var.alb_ingress_cidrs
  snapshot_bucket_name          = var.snapshot_bucket_name
  snapshot_bucket_prefix        = var.snapshot_bucket_prefix
  snapshot_bucket_force_destroy = var.snapshot_bucket_force_destroy
  sqlite_object_key             = var.sqlite_object_key
  schedule_enabled              = var.schedule_enabled
  schedule_timezone             = var.schedule_timezone
  api_start_schedule            = var.api_start_schedule
  api_stop_schedule             = var.api_stop_schedule
  tags                          = local.tags
}

module "lambda" {
  for_each = var.runtime_kind == "lambda" ? { active = true } : {}
  source   = "../../../modules/backend-lambda"

  resource_name_prefix        = var.resource_name_prefix
  cloudfront_distribution_arn = var.cloudfront_distribution_arn
  lambda_package_path         = var.lambda_package_path
  lambda_source_code_hash     = var.lambda_source_code_hash
  lambda_handler              = var.lambda_handler
  lambda_runtime              = var.lambda_runtime
  architectures               = var.lambda_architectures
  memory_size                 = var.lambda_memory_size
  timeout_seconds             = var.lambda_timeout_seconds
  quotes_bucket_name          = var.quotes_bucket_name
  quotes_bucket_prefix        = var.quotes_bucket_prefix
  quotes_bucket_force_destroy = var.quotes_bucket_force_destroy
  quotes_prefix               = var.quotes_prefix
  allowed_origins             = var.allowed_origins
  environment_variables       = var.lambda_environment_variables
  gmail_smtp_secret_name      = var.gmail_smtp_secret_name
  duration_alarm_threshold_ms = var.lambda_duration_alarm_threshold_ms
  alarm_actions               = var.alarm_actions
  tags                        = local.tags
}
