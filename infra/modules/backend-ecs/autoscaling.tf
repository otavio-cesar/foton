resource "aws_appautoscaling_target" "api" {
  count = var.schedule_enabled ? 1 : 0

  provider = aws.autoscaling

  max_capacity       = 1
  min_capacity       = 0
  resource_id        = "service/${aws_ecs_cluster.main.name}/${aws_ecs_service.api.name}"
  scalable_dimension = "ecs:service:DesiredCount"
  service_namespace  = "ecs"

  tags = var.tags
}

resource "aws_appautoscaling_scheduled_action" "api_start" {
  count = var.schedule_enabled ? 1 : 0

  provider = aws.autoscaling

  name               = "${var.resource_name_prefix}-api-start"
  service_namespace  = aws_appautoscaling_target.api[0].service_namespace
  resource_id        = aws_appautoscaling_target.api[0].resource_id
  scalable_dimension = aws_appautoscaling_target.api[0].scalable_dimension
  schedule           = var.api_start_schedule
  timezone           = var.schedule_timezone

  scalable_target_action {
    min_capacity = 1
    max_capacity = 1
  }
}

resource "aws_appautoscaling_scheduled_action" "api_stop" {
  count = var.schedule_enabled ? 1 : 0

  provider = aws.autoscaling

  name               = "${var.resource_name_prefix}-api-stop"
  service_namespace  = aws_appautoscaling_target.api[0].service_namespace
  resource_id        = aws_appautoscaling_target.api[0].resource_id
  scalable_dimension = aws_appautoscaling_target.api[0].scalable_dimension
  schedule           = var.api_stop_schedule
  timezone           = var.schedule_timezone

  scalable_target_action {
    min_capacity = 0
    max_capacity = 0
  }
}
