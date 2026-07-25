output "api_origin" {
  description = "Normalized origin contract consumed by the foundation."
  value = {
    kind        = "alb"
    domain_name = aws_lb.api.dns_name
  }
}

output "load_balancer_url" {
  description = "Direct ALB URL used for runtime validation before edge activation."
  value       = "http://${aws_lb.api.dns_name}"
}

output "snapshot_bucket" {
  description = "Disposable SQLite snapshot bucket."
  value       = aws_s3_bucket.snapshot.bucket
}

output "ecs_cluster_name" {
  description = "ECS cluster name."
  value       = aws_ecs_cluster.main.name
}

output "ecs_service_name" {
  description = "ECS service name."
  value       = aws_ecs_service.api.name
}

output "ecs_task_definition_arn" {
  description = "ECS task definition ARN."
  value       = aws_ecs_task_definition.api.arn
}
