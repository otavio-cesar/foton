resource "aws_cloudwatch_log_group" "api" {
  name              = local.api_log_group_name
  retention_in_days = var.log_retention_days

  tags = var.tags
}

resource "aws_ecs_cluster" "main" {
  name = var.resource_name_prefix

  tags = var.tags
}

resource "aws_ecs_task_definition" "api" {
  family                   = local.api_task_definition_key
  network_mode             = "awsvpc"
  requires_compatibilities = ["FARGATE"]
  cpu                      = var.api_cpu
  memory                   = var.api_memory
  execution_role_arn       = aws_iam_role.ecs_task_execution.arn
  task_role_arn            = aws_iam_role.api_task.arn

  container_definitions = jsonencode([
    {
      name      = local.api_container_name
      image     = var.api_image
      essential = true

      portMappings = [
        {
          containerPort = var.api_container_port
          hostPort      = var.api_container_port
          protocol      = "tcp"
        }
      ]

      environment = concat([
        {
          name  = "ASPNETCORE_URLS"
          value = "http://+:${var.api_container_port}"
        },
        {
          name  = "Database__EnsureCreatedOnStartup"
          value = "true"
        },
        {
          name  = "Database__Snapshot__BucketName"
          value = aws_s3_bucket.snapshot.bucket
        },
        {
          name  = "Database__Snapshot__ObjectKey"
          value = var.sqlite_object_key
        },
        {
          name  = "Database__Snapshot__LocalPath"
          value = "/app/data/foton.db"
        },
        {
          name  = "Database__Snapshot__Region"
          value = var.runtime_region
        }
        ], [
        for index, origin in var.allowed_origins : {
          name  = "Cors__AllowedOrigins__${index}"
          value = origin
        }
      ])

      logConfiguration = {
        logDriver = "awslogs"
        options = {
          awslogs-group         = aws_cloudwatch_log_group.api.name
          awslogs-region        = var.runtime_region
          awslogs-stream-prefix = "api"
        }
      }
    }
  ])

  tags = var.tags
}

resource "aws_ecs_service" "api" {
  name            = local.api_ecs_service_name
  cluster         = aws_ecs_cluster.main.id
  task_definition = aws_ecs_task_definition.api.arn
  desired_count   = var.api_desired_count

  capacity_provider_strategy {
    capacity_provider = var.capacity_provider
    weight            = 1
  }

  network_configuration {
    assign_public_ip = true
    security_groups  = [aws_security_group.api.id]
    subnets          = [for subnet in aws_subnet.public : subnet.id]
  }

  load_balancer {
    target_group_arn = aws_lb_target_group.api.arn
    container_name   = local.api_container_name
    container_port   = var.api_container_port
  }

  depends_on = [
    aws_lb_listener.api_http,
    aws_iam_role_policy_attachment.ecs_task_execution,
    aws_iam_role_policy.api_task_s3
  ]

  lifecycle {
    ignore_changes = [desired_count]
  }

  tags = var.tags
}
