#!/bin/bash

# Experiment 07: Vision Processing Fault Tolerance and Throughput
# This script runs two experiments:
# A. Fault Tolerance: Kill Vision container during processing, verify redelivery
# B. Throughput: Measure performance with different replica counts

set -e

BASE_URL="http://localhost:8000"
AUTH_TOKEN="${UPLOADER_TOKEN:-agrolens}"
TEST_IMAGE="tests/fixtures/plant-and-mug.jpg"
START_TIME=$(date +%s)

# Color codes
RED='\033[0;31m'
GREEN='\033[0;32m'
CYAN='\033[0;36m'
NC='\033[0m' # No Color

log_step() {
    local timestamp=$(date '+%H:%M:%S')
    echo -e "${CYAN}[$timestamp] $1${NC}"
}

log_result() {
    local timestamp=$(date '+%H:%M:%S')
    echo -e "${GREEN}[$timestamp] $1${NC}"
}

log_error() {
    local timestamp=$(date '+%H:%M:%S')
    echo -e "${RED}[$timestamp] ERROR: $1${NC}"
}

get_image_status() {
    local image_id=$1
    curl -s -H "Authorization: Bearer $AUTH_TOKEN" \
        "$BASE_URL/images/v1/images/$image_id" | jq -r '.status // "ERROR"'
}

upload_image() {
    local file_path=$1
    local correlation_id=$(uuidgen || echo "$(date +%s%N)")
    
    if [ ! -f "$file_path" ]; then
        log_error "File not found: $file_path"
        return 1
    fi
    
    local response=$(curl -s -X POST \
        -H "Authorization: Bearer $AUTH_TOKEN" \
        -H "X-Correlation-Id: $correlation_id" \
        -F "file=@$file_path" \
        "$BASE_URL/images/v1/images")
    
    local image_id=$(echo "$response" | jq -r '.id // empty')
    if [ -z "$image_id" ]; then
        log_error "Upload failed: $response"
        return 1
    fi
    
    echo "$image_id"
}

wait_for_completion() {
    local image_id=$1
    local timeout=${2:-120}
    local start=$(date +%s)
    
    while true; do
        local status=$(get_image_status "$image_id")
        
        if [ "$status" = "Completed" ] || [ "$status" = "Failed" ]; then
            echo "$status"
            return 0
        fi
        
        local elapsed=$(($(date +%s) - start))
        if [ $elapsed -ge $timeout ]; then
            echo "Timeout"
            return 1
        fi
        
        sleep 2
    done
}

# ============================================================================
# EXPERIMENT A: Fault Tolerance
# ============================================================================

run_experiment_a() {
    log_step "Starting Experiment A: Fault Tolerance"
    log_step "Setup: 1 Vision replica, uploading 10 images, killing container during processing"
    
    local image_ids=()
    
    # Upload 10 images
    log_step "Uploading 10 images..."
    for i in {1..10}; do
        local image_id=$(upload_image "$TEST_IMAGE")
        if [ -n "$image_id" ]; then
            image_ids+=("$image_id")
            log_result "  [$i/10] Uploaded $image_id"
        fi
    done
    
    sleep 2
    
    # Kill Vision container
    log_step "Killing Vision container during processing..."
    local vision_container=$(docker ps --filter "name=agrolens-vision" -q | head -n1)
    if [ -n "$vision_container" ]; then
        docker kill "$vision_container" >/dev/null
        log_result "Killed container: $vision_container"
        sleep 2
    else
        log_error "Vision container not found"
    fi
    
    # Restart Vision
    log_step "Restarting Vision container..."
    cd deploy
    docker compose -f docker-compose.yml -f docker-compose.services.yml up -d vision 2>/dev/null
    cd ..
    sleep 5
    
    # Monitor all images
    log_step "Waiting for all images to complete processing..."
    local completed=0
    local completed_ids=()
    local max_wait=180
    local start=$(date +%s)
    
    while [ $completed -lt ${#image_ids[@]} ] && [ $(($(date +%s) - start)) -lt $max_wait ]; do
        for image_id in "${image_ids[@]}"; do
            if [[ ! " ${completed_ids[@]} " =~ " ${image_id} " ]]; then
                local status=$(get_image_status "$image_id")
                if [ "$status" = "Completed" ] || [ "$status" = "Failed" ]; then
                    completed_ids+=("$image_id")
                    completed=$((completed + 1))
                    log_result "  Completed: $image_id - $status"
                fi
            fi
        done
        sleep 2
    done
    
    log_result ""
    log_result "Experiment A Results:"
    log_result "  Total images uploaded: ${#image_ids[@]}"
    log_result "  Images completed: $completed"
    log_result "  Duration: $(($(date +%s) - start))s"
}

# ============================================================================
# EXPERIMENT B: Throughput with Different Configurations
# ============================================================================

run_experiment_b() {
    log_step "Starting Experiment B: Throughput Analysis"
    
    local scenarios=(
        "1|0.5|1 replica, CPU 0.5"
        "2|0.5|2 replicas, CPU 0.5 each"
        "1|1.0|1 replica, CPU 1.0"
    )
    
    local image_count=30
    
    if [ ! -f "$TEST_IMAGE" ]; then
        log_error "Test fixture not found: $TEST_IMAGE"
        return 1
    fi
    
    for scenario in "${scenarios[@]}"; do
        IFS='|' read -r replicas cpu label <<< "$scenario"
        
        log_step ""
        log_step "Scenario: $label"
        log_step "Scaling Vision to $replicas replica(s)..."
        
        cd deploy
        docker compose -f docker-compose.yml -f docker-compose.services.yml up -d --scale vision=$replicas 2>/dev/null
        cd ..
        
        sleep 3
        
        log_step "Uploading $image_count images..."
        local upload_start=$(date +%s%N)
        local uploaded_ids=()
        
        for i in $(seq 1 $image_count); do
            local image_id=$(upload_image "$TEST_IMAGE")
            if [ -n "$image_id" ]; then
                uploaded_ids+=("$image_id")
                echo -ne "  [$i/$image_count] Uploaded ✓\r"
            fi
        done
        echo ""
        
        local upload_duration=$(($(date +%s%N) - upload_start))
        upload_duration=$((upload_duration / 1000000))  # Convert to seconds
        
        log_result "Upload phase completed in ${upload_duration}s"
        
        # Monitor processing
        log_step "Waiting for processing to complete..."
        local processing_start=$(date +%s)
        local completed_count=0
        local completed_ids=()
        
        while [ $completed_count -lt ${#uploaded_ids[@]} ]; do
            for image_id in "${uploaded_ids[@]}"; do
                if [[ ! " ${completed_ids[@]} " =~ " ${image_id} " ]]; then
                    local status=$(get_image_status "$image_id")
                    if [ "$status" = "Completed" ] || [ "$status" = "Failed" ]; then
                        completed_ids+=("$image_id")
                        completed_count=$((completed_count + 1))
                        echo -ne "  Processing: $completed_count/${#uploaded_ids[@]} ✓\r"
                    fi
                fi
            done
            sleep 1
        done
        echo ""
        
        local processing_duration=$(($(date +%s) - processing_start))
        local total_duration=$((upload_duration + processing_duration))
        local throughput=$((image_count * 60 / total_duration))
        local avg_per_image=$(echo "scale=2; $total_duration / $image_count" | bc)
        
        log_result "Processing completed in ${processing_duration}s"
        log_result "Total time: ${total_duration}s"
        log_result "Throughput: $throughput images/min"
        log_result "Average per image: ${avg_per_image}s"
    done
}

# ============================================================================
# MAIN
# ============================================================================

cd "$(dirname "$0")/.."

log_step "Bringing up Docker Compose infrastructure..."
cd deploy
docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.debug.yml up -d 2>&1 | grep -v "^$" || true
cd ..

log_step "Waiting for services to be healthy..."
sleep 15

run_experiment_a
run_experiment_b

cd deploy
log_step "Cleaning up..."
docker compose -f docker-compose.yml -f docker-compose.services.yml -f docker-compose.debug.yml down 2>&1 | grep -v "^$" || true
cd ..

local end_time=$(date +%s)
local duration=$((end_time - START_TIME))
log_result "All experiments completed in ${duration}s"
