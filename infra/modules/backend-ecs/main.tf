locals {
  availability_zones      = slice(data.aws_availability_zones.available.names, 0, var.availability_zone_count)
  snapshot_bucket_prefix  = var.snapshot_bucket_prefix != "" ? var.snapshot_bucket_prefix : "${var.resource_name_prefix}-sqlite-"
  api_log_group_name      = "/ecs/${var.resource_name_prefix}-api"
  api_container_name      = "api"
  api_load_balancer_name  = "${var.resource_name_prefix}-api"
  api_target_group_name   = "${var.resource_name_prefix}-api"
  api_ecs_service_name    = "${var.resource_name_prefix}-api"
  api_task_definition_key = "${var.resource_name_prefix}-api"
}

data "aws_availability_zones" "available" {
  state = "available"
}

data "aws_partition" "current" {}

data "aws_iam_policy_document" "ecs_tasks_assume_role" {
  statement {
    actions = ["sts:AssumeRole"]

    principals {
      type        = "Service"
      identifiers = ["ecs-tasks.amazonaws.com"]
    }
  }
}
